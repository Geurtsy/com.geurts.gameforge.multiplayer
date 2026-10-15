// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;
using System.Globalization;
using FishNet.Broadcast;
using FishNet.Connection;
using FishNet.Managing;
using FishNet.Object;
using FishNet.Transporting;
using Geurts.GameForge.God;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Geurts.GameForge.MultiplayerPrayers
{
    /// <summary>Observed local session lifecycle; HOSTING includes a successfully admitted local client.</summary>
    public enum COOP_SESSION_STATE { IDLE, STARTING_HOST, JOINING, HOSTING, CONNECTED, LEAVING, FAILED, DISPOSED }
    /// <summary>Fixed-size authenticated admission message; compatibility is independent of account authentication.</summary>
    public struct CoopHello : IBroadcast { public ushort Protocol; public uint Fingerprint; }
    /// <summary>Reliable one-time admission acknowledgement after readiness and authoritative spawn.</summary>
    public struct CoopWelcome : IBroadcast { public ushort Protocol; }

    /// <summary>God-owned explicit client-host lifecycle, bounded admission, server-owned spawning and actual FishNet RTT observations.</summary>
    /// <remarks>Host migration and automatic reconnect are deliberately unsupported. Resolve this service through God; never create a competing manager.</remarks>
    public sealed class MultiplayerSessionService : IDisposable, IForgeNetworkContext
    {
        private sealed class Admission { internal bool Hello, Scenes, Spawned; internal double Deadline; }
        private readonly BrickContext _context;
        private readonly MultiplayerConfiguration _configuration;
        private readonly Dictionary<NetworkConnection, Admission> _admissions = new Dictionary<NetworkConnection, Admission>(8);
        private readonly List<NetworkConnection> _expired = new List<NetworkConnection>(8);
        private readonly LatencyWindow _latency = new LatencyWindow();
        private MultiplayerNetworkProfile _profile;
        private NetworkManager _manager;
        private bool _hostRequested, _clientRequested, _disposed;
        private IDisposable _diagnosticsRegistration;
        private IDisposable _steamLifetime;
        private bool _steamTransportClosed;
        private double _deadline;
        private uint _fingerprint;
        public COOP_SESSION_STATE State { get; private set; }
        public string Result { get; private set; } = "Idle. Choose Host or Join explicitly.";
        public string CleanupFailure { get; private set; } = "";
        public NetworkManager Manager => _manager;
        public bool IsConnected => State == COOP_SESSION_STATE.HOSTING || State == COOP_SESSION_STATE.CONNECTED;
        public bool HasHostAuthority => _manager && _manager.IsServerStarted;
        public int PingMilliseconds => IsConnected && _latency.Read().HasSamples ? (int)_latency.Read().AverageMilliseconds : -1;
        public int AdmittedPlayers { get { int count = 0; foreach (Admission admission in _admissions.Values) if (admission.Spawned) count++; return count; } }
        public LatencySnapshot Latency => _latency.Read();
        public bool SteamLifetimeBound => _steamLifetime != null;
        public ulong ServerReceivedBytes { get; private set; }
        public ulong ClientReceivedBytes { get; private set; }
        public ulong ServerReceivedPackets { get; private set; }
        public ulong ClientReceivedPackets { get; private set; }
        public int MaximumReceivedPacketBytes { get; private set; }
        internal MultiplayerConfiguration Configuration => _configuration;

        internal MultiplayerSessionService(BrickContext context, MultiplayerConfiguration configuration)
        { _context = context; _configuration = JsonUtility.FromJson<MultiplayerConfiguration>(JsonUtility.ToJson(configuration)); }

        /// <summary>Binds the optional integration owner's dependency-ordered stop before the Steam native owner stops.</summary>
        /// <param name="owner">God context for the separately installed Steam integration brick.</param>
        /// <returns>An idempotent lease; its release closes Steam transport callbacks while the native owner is still alive.</returns>
        public IDisposable BindSteamLifetime(BrickContext owner)
        {
            if (_disposed) throw new ObjectDisposedException(nameof(MultiplayerSessionService));
            if (owner == null || owner.Owner != "com.geurts.gameforge.multiplayerprayers.steam") throw new ArgumentException("Use the optional Multiplayer Prayers Steam integration owner.", nameof(owner));
            if (_steamLifetime != null) throw new InvalidOperationException("A Steam multiplayer lifetime is already bound.");
            _steamLifetime = new ForgeRegistration(() =>
            {
                _steamLifetime = null;
                if (_disposed || !_manager || _profile.Transport != COOP_TRANSPORT.STEAM_P2P) return;
                Fail("Steam integration/native owner stopped. Transport closed before native shutdown. Start a fresh supported Steam session before retrying.");
                ShutdownTransport(); _steamTransportClosed = true;
            });
            return _steamLifetime;
        }

        /// <summary>Starts a server then its local client on the selected profile, including the local player within the 2–8 player cap.</summary>
        /// <param name="profile">Reviewed inactive root and pawn.</param><param name="port">Local UDP port; Steam P2P uses its configured virtual port.</param>
        public void Host(MultiplayerNetworkProfile profile, ushort port = 7770)
        {
            Prepare(profile, port); _hostRequested = true; State = COOP_SESSION_STATE.STARTING_HOST; Result = "Starting host and local client…";
            if (!_manager.ServerManager.StartConnection()) Fail("Server transport refused to start. Check port availability and transport prerequisites.");
        }
        /// <summary>Joins a local IP/DNS host or exact SteamID64; no native session is initialized by this action.</summary>
        /// <param name="profile">Same compatible profile as the host.</param><param name="address">Local address or host SteamID64.</param><param name="port">Local UDP port.</param>
        public void Join(MultiplayerNetworkProfile profile, string address, ushort port = 7770)
        {
            if (!IsValidAddress(profile ? profile.Transport : COOP_TRANSPORT.LOCAL_TUGBOAT, address)) throw new ArgumentException("Enter an IP/DNS address (max 253 characters) or a nonzero SteamID64 without whitespace.", nameof(address));
            Prepare(profile, port); State = COOP_SESSION_STATE.JOINING; Result = "Connecting and checking host compatibility…"; _clientRequested = true;
            if (!_manager.ClientManager.StartConnection(address)) Fail("Client transport refused to start. Check the host address and prerequisites.");
        }
        /// <summary>Checks a bounded endpoint before any socket operation.</summary>
        /// <param name="transport">Selected endpoint format.</param><param name="address">Untrusted authored endpoint.</param><returns>Whether the endpoint has an admissible format.</returns>
        public static bool IsValidAddress(COOP_TRANSPORT transport, string address)
        {
            if (string.IsNullOrWhiteSpace(address) || address.Length > 253) return false;
            foreach (char value in address) if (char.IsWhiteSpace(value) || char.IsControl(value)) return false;
            return transport != COOP_TRANSPORT.STEAM_P2P || (address.Length == 17 && ulong.TryParse(address, NumberStyles.None, CultureInfo.InvariantCulture, out ulong id) && id != 0);
        }
        private void Prepare(MultiplayerNetworkProfile profile, ushort port)
        {
            if (_disposed) throw new ObjectDisposedException(nameof(MultiplayerSessionService));
            if (!Application.isPlaying) throw new InvalidOperationException("Host/Join requires Play from the retained bootstrap.");
            if (State != COOP_SESSION_STATE.IDLE && State != COOP_SESSION_STATE.FAILED) throw new InvalidOperationException("Leave the current session and wait for it to stop first.");
            if (port == 0) throw new ArgumentOutOfRangeException(nameof(port));
            string issue = profile ? profile.ValidateProfile() : "Assign a multiplayer network profile.";
            if (!string.IsNullOrEmpty(issue)) throw new InvalidOperationException(issue);
            if (profile.Transport == COOP_TRANSPORT.STEAM_P2P && (!SteamLifetimeBound || !SteamReady())) throw new InvalidOperationException("Steam P2P requires its optional lifecycle integration and the Steam brick's READY native session. Install/enable both first; local development can use Tugboat.");
            if (profile.Transport == COOP_TRANSPORT.STEAM_P2P && _steamTransportClosed) throw new InvalidOperationException("The previous Steam transport was shut down. Re-enable Multiplayer Prayers in a fresh supported native session before retrying.");
            if (_manager && _profile != profile) throw new InvalidOperationException("A different profile requires stopping/re-enabling this brick to release the existing manager.");
            if (_manager && (_manager.TransportManager.Transport.GetConnectionState(true) != LocalConnectionState.Stopped || _manager.TransportManager.Transport.GetConnectionState(false) != LocalConnectionState.Stopped))
                throw new InvalidOperationException("The previous transport is still stopping. Wait before retrying.");
            Scene scene = ForgeBootstrap.RequireOwnershipScene();
            if (!_manager)
            {
                if (NetworkManager.Instances.Count != 0) throw new InvalidOperationException("Another FishNet manager already exists. Keep one Multiplayer Prayers owner.");
                if (ForgeDiagnostics.Network != null) throw new InvalidOperationException("Another diagnostics network provider is registered. Release the competing owner first.");
                _profile = profile;
                var root = UnityEngine.Object.Instantiate(profile.ManagerPrefab.gameObject); root.name = "CTRL_Multiplayer_NetworkHost";
                SceneManager.MoveGameObjectToScene(root, scene);
                _manager = root.GetComponent<NetworkManager>();
                var driver = root.AddComponent<MultiplayerNetworkDriver>(); driver.Initialize(this);
                root.SetActive(true);
                if (!_manager.Initialized) { UnityEngine.Object.Destroy(root); _manager = null; throw new InvalidOperationException("FishNet failed to initialize the authored root."); }
                _manager.TimeManager.SetTickRate((ushort)_configuration.simulationTickRate);
                _manager.GetComponent<FishNet.Managing.Predicting.PredictionManager>().SetMaximumServerReplicates(3);
                _manager.ServerManager.OnServerConnectionState += ServerState;
                _manager.ServerManager.OnAuthenticationResult += Authenticated;
                _manager.ServerManager.OnRemoteConnectionState += RemoteState;
                _manager.SceneManager.OnClientLoadedStartScenes += ScenesReady;
                _manager.ClientManager.OnClientConnectionState += ClientState;
                _manager.ClientManager.OnAuthenticated += SendHello;
                _manager.ServerManager.RegisterBroadcast<CoopHello>(ReceiveHello);
                _manager.ClientManager.RegisterBroadcast<CoopWelcome>(ReceiveWelcome);
                _manager.TimeManager.OnRoundTripTimeUpdated += RecordRtt;
                _manager.TransportManager.Transport.OnServerReceivedData += ServerReceived;
                _manager.TransportManager.Transport.OnClientReceivedData += ClientReceived;
                _diagnosticsRegistration = ForgeDiagnostics.RegisterNetwork(this);
            }
            _manager.TransportManager.Transport.SetPort(port);
            _manager.TransportManager.Transport.SetMaximumClients(_configuration.maximumPlayers);
            if (_manager.TransportManager.Transport is FishNet.Transporting.Tugboat.Tugboat local) { local.SetTimeout(8, false); local.SetTimeout(8, true); }
            _hostRequested = false; _clientRequested = false; _admissions.Clear(); _latency.Clear(); _deadline = Time.realtimeSinceStartupAsDouble + 15;
            _fingerprint = profile.Fingerprint(_configuration); CleanupFailure = "";
            ServerReceivedBytes = ClientReceivedBytes = ServerReceivedPackets = ClientReceivedPackets = 0; MaximumReceivedPacketBytes = 0;
        }
        private bool SteamReady() => _context.TryGet<IForgePlatformStatus>(out var status) && status.Snapshot.ProviderId == "steam" &&
            status.Snapshot.Availability == FORGE_PLATFORM_AVAILABILITY.READY && status.Snapshot.NativeSessionReady;
        private void ServerState(ServerConnectionStateArgs args)
        {
            if (_disposed) return;
            if (args.ConnectionState == LocalConnectionState.Started && _hostRequested && !_clientRequested && State == COOP_SESSION_STATE.STARTING_HOST)
            {
                _clientRequested = true;
                string address = "localhost";
                if (_profile.Transport == COOP_TRANSPORT.STEAM_P2P)
                {
                    if (!_context.TryGet<IForgePlatformIdentity>(out var source) || !source.TryGetIdentity(out var identity) || identity.ProviderId != "steam" || !IsValidAddress(COOP_TRANSPORT.STEAM_P2P, identity.UserId))
                    { Fail("Steam host has no valid cached Steam identity. Restore the Steam brick before retrying."); return; }
                    address = identity.UserId;
                }
                if (!_manager.ClientManager.StartConnection(address)) Fail("Host's local client could not start; server stopped.");
            }
            else if (args.ConnectionState == LocalConnectionState.Stopped)
            {
                _admissions.Clear();
                if (State != COOP_SESSION_STATE.LEAVING && State != COOP_SESSION_STATE.FAILED && _hostRequested) Fail("Host server stopped. The session ended; host migration is unsupported.");
            }
        }
        private void ClientState(ClientConnectionStateArgs args)
        {
            if (_disposed) return;
            if (args.ConnectionState == LocalConnectionState.Stopped && State != COOP_SESSION_STATE.LEAVING && State != COOP_SESSION_STATE.FAILED && _clientRequested)
                Fail("Connection ended or host unavailable. Check the host/profile, then retry Join explicitly. Host migration is unsupported.");
        }
        private void Authenticated(NetworkConnection connection, bool authenticated)
        {
            if (!authenticated || !connection.IsActive) return;
            if (!_hostRequested || (State != COOP_SESSION_STATE.STARTING_HOST && State != COOP_SESSION_STATE.HOSTING)) { connection.Disconnect(true); return; }
            if (_admissions.Count >= _configuration.maximumPlayers) { connection.Disconnect(true); return; }
            _admissions[connection] = new Admission { Deadline = Time.realtimeSinceStartupAsDouble + 8 };
        }
        private void SendHello() => _manager.ClientManager.Broadcast(new CoopHello { Protocol = 1, Fingerprint = _fingerprint }, Channel.Reliable);
        private void ReceiveHello(NetworkConnection connection, CoopHello message, Channel channel)
        {
            if (!_admissions.TryGetValue(connection, out var admission) || admission.Hello || message.Protocol != 1 || message.Fingerprint != _fingerprint)
            { connection.Disconnect(true); return; }
            admission.Hello = true; TrySpawn(connection, admission);
        }
        private void ScenesReady(NetworkConnection connection, bool asServer)
        { if (asServer && _admissions.TryGetValue(connection, out var admission)) { admission.Scenes = true; TrySpawn(connection, admission); } }
        private void TrySpawn(NetworkConnection connection, Admission admission)
        {
            if (admission.Spawned || !admission.Hello || !admission.Scenes || !connection.IsAuthenticated || !connection.IsActive) return;
            admission.Spawned = true;
            int slot = 0; bool used;
            do { used = false; foreach (var pair in _manager.ServerManager.Objects.Spawned) if (Vector3.Distance(pair.Value.transform.position, new Vector3(slot * 2 - 7, 0, 0)) < 1) used = true; if (used) slot++; } while (used && slot < 8);
            NetworkObject pawn = UnityEngine.Object.Instantiate(_profile.PlayerPrefab.GetComponent<NetworkObject>(), new Vector3(slot * 2 - 7, 0, 0), Quaternion.identity);
            SceneManager.MoveGameObjectToScene(pawn.gameObject, _manager.gameObject.scene);
            _manager.ServerManager.Spawn(pawn, connection);
            _manager.SceneManager.AddOwnerToDefaultScene(pawn);
            _manager.ServerManager.Broadcast(connection, new CoopWelcome { Protocol = 1 }, true, Channel.Reliable);
        }
        private void ReceiveWelcome(CoopWelcome message, Channel channel)
        { if (State != COOP_SESSION_STATE.STARTING_HOST && State != COOP_SESSION_STATE.JOINING) return; if (message.Protocol != 1) { Fail("Host admission protocol is unsupported."); return; } State = _hostRequested ? COOP_SESSION_STATE.HOSTING : COOP_SESSION_STATE.CONNECTED; Result = _hostRequested ? "Hosting. Local player admitted; remote players may join." : "Connected. Host owns authoritative gameplay."; }
        private void RemoteState(NetworkConnection connection, RemoteConnectionStateArgs args)
        { if (args.ConnectionState == RemoteConnectionState.Stopped) _admissions.Remove(connection); }
        private void RecordRtt(long milliseconds) { if (milliseconds >= 0 && milliseconds <= 600000) _latency.Record(milliseconds); }
        private void ServerReceived(ServerReceivedDataArgs args) { ServerReceivedBytes += (ulong)args.Data.Count; ServerReceivedPackets++; MaximumReceivedPacketBytes = Math.Max(MaximumReceivedPacketBytes, args.Data.Count); }
        private void ClientReceived(ClientReceivedDataArgs args) { ClientReceivedBytes += (ulong)args.Data.Count; ClientReceivedPackets++; MaximumReceivedPacketBytes = Math.Max(MaximumReceivedPacketBytes, args.Data.Count); }
        internal void Poll()
        {
            if (_disposed || !_manager) return;
            if (_profile.Transport == COOP_TRANSPORT.STEAM_P2P && State != COOP_SESSION_STATE.IDLE && State != COOP_SESSION_STATE.FAILED && State != COOP_SESSION_STATE.LEAVING && !SteamReady()) { Fail("Steam native owner became unavailable; session stopped."); return; }
            if ((State == COOP_SESSION_STATE.STARTING_HOST || State == COOP_SESSION_STATE.JOINING) && Time.realtimeSinceStartupAsDouble > _deadline) Fail("Connection/admission timed out after 15 seconds. Check host compatibility, capacity and transport.");
            _expired.Clear(); foreach (var pair in _admissions) if (!pair.Value.Spawned && Time.realtimeSinceStartupAsDouble > pair.Value.Deadline) _expired.Add(pair.Key);
            foreach (var connection in _expired) { connection.Disconnect(true); _admissions.Remove(connection); }
            if (State == COOP_SESSION_STATE.LEAVING && _manager.TransportManager.Transport.GetConnectionState(true) == LocalConnectionState.Stopped && _manager.TransportManager.Transport.GetConnectionState(false) == LocalConnectionState.Stopped)
            { State = COOP_SESSION_STATE.IDLE; _admissions.Clear(); _latency.Clear(); Result = "Left session. Ready for an explicit Host or Join."; }
        }
        /// <summary>Stops the local client and owned server; a host leaving ends the session for everyone.</summary>
        public void Leave()
        { if (_disposed) return; State = COOP_SESSION_STATE.LEAVING; Result = "Leaving session…"; StopTransport(); if (!_manager) { State = COOP_SESSION_STATE.IDLE; Result = "Idle."; } }
        private void Fail(string reason) { State = COOP_SESSION_STATE.FAILED; Result = reason; StopTransport(); _latency.Clear(); }
        private void StopTransport()
        {
            _hostRequested = false; _clientRequested = false; if (!_manager) return;
            try { _manager.ClientManager.StopConnection(); } catch (Exception error) { CloseFailure(error); }
            try { _manager.ServerManager.StopConnection(true); } catch (Exception error) { CloseFailure(error); }
        }
        private void ShutdownTransport() { try { _manager.TransportManager.Transport.Shutdown(); } catch (Exception error) { CloseFailure(error); } }
        private void CloseFailure(Exception error)
        { CleanupFailure = "Transport cleanup failed: " + error.Message; Result = CleanupFailure + ". Start a fresh supported session."; if (!_disposed) State = COOP_SESSION_STATE.FAILED; }
        /// <summary>Withdraws callbacks and destroys the bootstrap-owned manager on God stop; repeated disposal is safe.</summary>
        public void Dispose()
        {
            if (_disposed) return; _disposed = true; StopTransport();
            if (_manager)
            {
                // Synchronously close vendor sockets/callbacks before a dependency owner can shut down native Steam.
                ShutdownTransport();
                _manager.ServerManager.OnServerConnectionState -= ServerState; _manager.ServerManager.OnAuthenticationResult -= Authenticated; _manager.ServerManager.OnRemoteConnectionState -= RemoteState;
                _manager.SceneManager.OnClientLoadedStartScenes -= ScenesReady; _manager.ClientManager.OnClientConnectionState -= ClientState; _manager.ClientManager.OnAuthenticated -= SendHello;
                _manager.ServerManager.UnregisterBroadcast<CoopHello>(ReceiveHello); _manager.ClientManager.UnregisterBroadcast<CoopWelcome>(ReceiveWelcome); _manager.TimeManager.OnRoundTripTimeUpdated -= RecordRtt;
                _manager.TransportManager.Transport.OnServerReceivedData -= ServerReceived; _manager.TransportManager.Transport.OnClientReceivedData -= ClientReceived;
                UnityEngine.Object.Destroy(_manager.gameObject); _manager = null;
            }
            _steamLifetime?.Dispose(); _steamLifetime = null;
            _diagnosticsRegistration?.Dispose(); _diagnosticsRegistration = null;
            _admissions.Clear(); _latency.Clear(); State = COOP_SESSION_STATE.DISPOSED; Result = string.IsNullOrEmpty(CleanupFailure) ? "Multiplayer brick stopped." : "Multiplayer stopped with " + CleanupFailure;
        }
    }
}
