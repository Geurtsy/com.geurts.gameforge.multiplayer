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
using Geurts.GameForge.Multiplayer.FishNet;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Geurts.GameForge.Multiplayer.Cooperative
{
    /// <summary>Observed cooperative lifecycle; hosting includes an admitted local client.</summary>
    public enum COOP_SESSION_STATE { IDLE, STARTING_HOST, JOINING, HOSTING, CONNECTED, LEAVING, FAILED, DISPOSED }
    /// <summary>Fixed-size compatibility greeting, separate from account authentication.</summary>
    public struct CoopHello : IBroadcast { public ushort Protocol; public uint Fingerprint; }
    /// <summary>Reliable acknowledgement after compatibility, readiness and spawning.</summary>
    public struct CoopWelcome : IBroadcast { public ushort Protocol; }

    /// <summary>Small-party admission, spawning and observations over Multiplayer's shared runtime and protocol.</summary>
    /// <remarks>Help: use generated cooperative controls in retained bootstrap. Construction is passive. Host or Join explicitly, use Connection for admitted application messages, then Leave. God disable also disposes this backend.</remarks>
    public sealed class MultiplayerSessionService : IDisposable, IForgeNetworkContext, IGameForgeMultiplayerBackend, IGameForgeMultiplayerLifetimeBackend
    {
        /// <summary>Bounds readiness retained for one authenticated connection.</summary>
        private sealed class Admission { internal bool Hello, Scenes, Spawned; internal double Deadline; }
        private readonly MultiplayerSettings _settings;
        private readonly MultiplayerConfiguration _configuration;
        private readonly Dictionary<NetworkConnection, Admission> _admissions = new Dictionary<NetworkConnection, Admission>(8);
        private readonly List<NetworkConnection> _expired = new List<NetworkConnection>(8);
        private readonly LatencyWindow _latency = new LatencyWindow();
        private MultiplayerNetworkProfile _profile;
        private MultiplayerNetworkConfiguration _templates;
        private MultiplayerSessionRuntime _runtime;
        private NetworkManager _manager;
        private IDisposable _diagnosticsRegistration, _backendRegistration;
        private bool _hostRequested, _clientRequested, _disposed, _closing;
        private double _deadline;
        private uint _fingerprint;
        private MultiplayerSessionSnapshot _snapshot = MultiplayerSessionSnapshot.Unavailable("Choose Host or Join explicitly.");
        public COOP_SESSION_STATE State { get; private set; }
        public string Result { get; private set; } = "Idle. Choose Host or Join explicitly.";
        public string CleanupFailure { get; private set; } = "";
        public NetworkManager Manager => _manager;
        public MultiplayerConnection Connection { get; private set; }
        public bool IsConnected => State == COOP_SESSION_STATE.HOSTING || State == COOP_SESSION_STATE.CONNECTED;
        public bool HasHostAuthority => _manager && _manager.IsServerStarted;
        public int PingMilliseconds
        {
            get
            {
                if (!IsConnected) return -1;
                LatencySnapshot latency = _latency.Read();
                return latency.HasSamples ? (int)latency.AverageMilliseconds : -1;
            }
        }
        public int AdmittedPlayers { get { int count = 0; foreach (Admission value in _admissions.Values) if (value.Spawned) count++; return count; } }
        public LatencySnapshot Latency => _latency.Read();
        public ulong ServerReceivedBytes { get; private set; }
        public ulong ClientReceivedBytes { get; private set; }
        public ulong ServerReceivedPackets { get; private set; }
        public ulong ClientReceivedPackets { get; private set; }
        public int MaximumReceivedPacketBytes { get; private set; }
        public string BackendId => "fishnet_cooperative_session";
        public MultiplayerSessionSnapshot Snapshot => _snapshot;
        public event Action<MultiplayerSessionSnapshot> Changed;
        internal MultiplayerConfiguration Configuration => _configuration;

        /// <summary>Freezes validated unified defaults without acquiring a manager, socket or native session.</summary>
        public MultiplayerSessionService(MultiplayerSettings settings)
        {
            if (settings == null) throw new ArgumentNullException(nameof(settings));
            string issue = settings.Validate();
            if (issue.Length != 0) throw new ArgumentException(issue, nameof(settings));
            _settings = settings.Copy(); _configuration = _settings.cooperative;
        }
        /// <summary>Starts the server before its local client, with identical local and remote admission.</summary>
        public void Host(MultiplayerNetworkProfile profile, ushort port = 7770)
        {
            Prepare(profile, port); _hostRequested = true;
            SetState(COOP_SESSION_STATE.STARTING_HOST, "Starting host and local client…");
            try { if (!Connection.StartServer()) Fail("Server transport refused startup. Check port and prerequisites."); }
            catch (Exception error) { Fail(error.GetBaseException().Message); }
        }
        /// <summary>Joins a selected local address or Steam identity through the shared runtime.</summary>
        public void Join(MultiplayerNetworkProfile profile, string address, ushort port = 7770)
        {
            if (!IsValidAddress(profile ? profile.Transport : COOP_TRANSPORT.LOCAL_TUGBOAT, address)) throw new ArgumentException("Enter a bounded IP/DNS address or nonzero SteamID64 without whitespace.", nameof(address));
            Prepare(profile, port); _clientRequested = true;
            SetState(COOP_SESSION_STATE.JOINING, "Connecting and checking host compatibility…");
            try { if (!Connection.StartClient(address)) Fail("Client transport refused startup. Check host and prerequisites."); }
            catch (Exception error) { Fail(error.GetBaseException().Message); }
        }
        /// <summary>Checks the endpoint boundary before any socket or native acquisition.</summary>
        public static bool IsValidAddress(COOP_TRANSPORT transport, string address)
        {
            if (string.IsNullOrWhiteSpace(address) || address.Length > 253) return false;
            foreach (char value in address) if (char.IsWhiteSpace(value) || char.IsControl(value)) return false;
            return transport != COOP_TRANSPORT.STEAM_P2P || (address.Length == 17 && ulong.TryParse(address, NumberStyles.None, CultureInfo.InvariantCulture, out ulong identity) && identity != 0);
        }
        /// <summary>Claims the sole backend after passive profile and God-lifecycle checks.</summary>
        private void Prepare(MultiplayerNetworkProfile profile, ushort port)
        {
            if (_disposed) throw new ObjectDisposedException(nameof(MultiplayerSessionService));
            if (!Application.isPlaying) throw new InvalidOperationException("Host/Join requires Play from retained bootstrap.");
            if (State != COOP_SESSION_STATE.IDLE && State != COOP_SESSION_STATE.FAILED) throw new InvalidOperationException("Leave the current session first.");
            if (_runtime != null) CloseSession();
            if (BrickHost.Current == null || !BrickHost.Current.TryGet<IGameForgeMultiplayerService>(out _)) throw new InvalidOperationException("Enable Multiplayer in God first.");
            if (port == 0) throw new ArgumentOutOfRangeException(nameof(port));
            string issue = profile ? profile.ValidateProfile() : "Assign the generated cooperative network profile.";
            if (issue.Length != 0) throw new InvalidOperationException(issue);
            if ((profile.Transport == COOP_TRANSPORT.STEAM_P2P) != _settings.steamNetworking) throw new InvalidOperationException("Select matching local/Steam defaults in Multiplayer and re-enable the brick before using this profile.");
            if (NetworkManager.Instances.Count != 0 || MultiplayerBackendRegistry.Current != null) throw new InvalidOperationException("Another multiplayer session owns FishNet. Stop it before starting cooperative play.");
            if (ForgeDiagnostics.Network != null) throw new InvalidOperationException("Release the existing diagnostics network provider first.");
            CleanupFailure = ""; _profile = profile; _fingerprint = profile.Fingerprint(_configuration);
            _deadline = Time.realtimeSinceStartupAsDouble + 15; _latency.Clear();
            ServerReceivedBytes = ClientReceivedBytes = ServerReceivedPackets = ClientReceivedPackets = 0; MaximumReceivedPacketBytes = 0;
            try
            {
                _backendRegistration = MultiplayerBackendRegistry.Register(this);
                _templates = ScriptableObject.CreateInstance<MultiplayerNetworkConfiguration>();
                _templates.name = "DATA_Multiplayer_CooperativeSessionTemplates";
                _templates.LocalTemplate = profile.Transport == COOP_TRANSPORT.LOCAL_TUGBOAT ? profile.ManagerPrefab : null;
                _templates.SteamTemplate = profile.Transport == COOP_TRANSPORT.STEAM_P2P ? profile.ManagerPrefab : null;
                var settings = _settings.Copy(); settings.localPort = port;
                _runtime = new MultiplayerSessionRuntime(_templates, settings, _configuration.maximumPlayers);
                Connection = _runtime.CreateConnection(ForgeBootstrap.RequireOwnershipScene(), profile.SessionIdentity, profile.Protocol.CreateContract(), IsAdmittedPeer);
                _manager = _runtime.Manager;
                _manager.TimeManager.SetTickRate((ushort)_configuration.simulationTickRate);
                _manager.GetComponent<global::FishNet.Managing.Predicting.PredictionManager>().SetMaximumServerReplicates(3);
                _manager.gameObject.AddComponent<MultiplayerNetworkDriver>().Initialize(this);
                Subscribe();
                if (_manager.TransportManager.Transport is global::FishNet.Transporting.Tugboat.Tugboat local) { local.SetTimeout(8, false); local.SetTimeout(8, true); }
                _diagnosticsRegistration = ForgeDiagnostics.RegisterNetwork(this);
                // The token detaches cooperative callbacks before manager/native destruction.
                _runtime.Own(new ForgeRegistration(NativeWithdrawn));
            }
            catch { CloseSession(); throw; }
        }
        /// <summary>Gates general messages until this exact peer completes cooperative admission.</summary>
        private bool IsAdmittedPeer(int peer)
        {
            if (!_manager) return false;
            if (!_manager.IsServerStarted) return IsConnected;
            return _manager.ServerManager.Clients.TryGetValue(peer, out var connection) && _admissions.TryGetValue(connection, out var admission) && admission.Spawned;
        }
        /// <summary>Subscribes only to this runtime's manager and delivered segment observations.</summary>
        private void Subscribe()
        {
            _manager.ServerManager.OnServerConnectionState += ServerState; _manager.ServerManager.OnAuthenticationResult += Authenticated;
            _manager.ServerManager.OnRemoteConnectionState += RemoteState; _manager.SceneManager.OnClientLoadedStartScenes += ScenesReady;
            _manager.ClientManager.OnClientConnectionState += ClientState; _manager.ClientManager.OnAuthenticated += SendHello;
            _manager.ServerManager.RegisterBroadcast<CoopHello>(ReceiveHello); _manager.ClientManager.RegisterBroadcast<CoopWelcome>(ReceiveWelcome);
            _manager.TimeManager.OnRoundTripTimeUpdated += RecordRoundTripTime;
            _manager.TransportManager.Transport.OnServerReceivedData += ServerReceived; _manager.TransportManager.Transport.OnClientReceivedData += ClientReceived;
            Connection.Failed += ConnectionFailed;
        }
        /// <summary>Removes callbacks while the manager and native transport remain valid.</summary>
        private void Unsubscribe()
        {
            if (!_manager) return;
            _manager.ServerManager.OnServerConnectionState -= ServerState; _manager.ServerManager.OnAuthenticationResult -= Authenticated;
            _manager.ServerManager.OnRemoteConnectionState -= RemoteState; _manager.SceneManager.OnClientLoadedStartScenes -= ScenesReady;
            _manager.ClientManager.OnClientConnectionState -= ClientState; _manager.ClientManager.OnAuthenticated -= SendHello;
            _manager.ServerManager.UnregisterBroadcast<CoopHello>(ReceiveHello); _manager.ClientManager.UnregisterBroadcast<CoopWelcome>(ReceiveWelcome);
            _manager.TimeManager.OnRoundTripTimeUpdated -= RecordRoundTripTime;
            _manager.TransportManager.Transport.OnServerReceivedData -= ServerReceived; _manager.TransportManager.Transport.OnClientReceivedData -= ClientReceived;
            if (Connection != null) Connection.Failed -= ConnectionFailed;
        }
        /// <summary>Starts the host's real local client only after server startup completes.</summary>
        private void ServerState(ServerConnectionStateArgs arguments)
        {
            if (_closing || _disposed) return;
            if (arguments.ConnectionState == LocalConnectionState.Started && _hostRequested && !_clientRequested && State == COOP_SESSION_STATE.STARTING_HOST)
            {
                _clientRequested = true;
                string address = _settings.steamNetworking ? _runtime.UserId.ToString(CultureInfo.InvariantCulture) : "127.0.0.1";
                if (!Connection.StartClient(address)) Fail("Host's local client could not start.");
            }
            else if (arguments.ConnectionState == LocalConnectionState.Stopped && _hostRequested) Fail("Host server stopped. Host migration is unsupported.");
        }
        /// <summary>Reports host loss and local-client failures without automatic reconnect.</summary>
        private void ClientState(ClientConnectionStateArgs arguments)
        { if (!_closing && !_disposed && arguments.ConnectionState == LocalConnectionState.Stopped && _clientRequested) Fail("Connection ended or host unavailable. Retry Join explicitly; host migration is unsupported."); }
        /// <summary>Retains bounded readiness for each authenticated remote or local host client.</summary>
        private void Authenticated(NetworkConnection connection, bool authenticated)
        {
            if (!authenticated || !connection.IsActive) return;
            if (!_hostRequested || _admissions.Count >= _configuration.maximumPlayers) { connection.Disconnect(true); return; }
            _admissions[connection] = new Admission { Deadline = Time.realtimeSinceStartupAsDouble + 8 };
        }
        /// <summary>Sends compatibility only after FishNet authentication.</summary>
        private void SendHello() => _manager.ClientManager.Broadcast(new CoopHello { Protocol = 1, Fingerprint = _fingerprint }, Channel.Reliable);
        /// <summary>Rejects repeated or incompatible greetings before server spawning.</summary>
        private void ReceiveHello(NetworkConnection connection, CoopHello message, Channel channel)
        {
            if (!_admissions.TryGetValue(connection, out var admission) || admission.Hello || message.Protocol != 1 || message.Fingerprint != _fingerprint) { connection.Disconnect(true); return; }
            admission.Hello = true; TrySpawn(connection, admission);
        }
        /// <summary>Combines actual scene readiness and compatibility regardless of callback order.</summary>
        private void ScenesReady(NetworkConnection connection, bool asServer)
        { if (asServer && _admissions.TryGetValue(connection, out var admission)) { admission.Scenes = true; TrySpawn(connection, admission); } }
        /// <summary>Spawns exactly one owned pawn per admitted ready connection on the server.</summary>
        private void TrySpawn(NetworkConnection connection, Admission admission)
        {
            if (admission.Spawned || !admission.Hello || !admission.Scenes || !connection.IsAuthenticated || !connection.IsActive) return;
            int slot = 0; bool used;
            do
            {
                used = false;
                foreach (var pair in _manager.ServerManager.Objects.Spawned) if (Vector3.Distance(pair.Value.transform.position, new Vector3(slot * 2 - 7, 0, 0)) < 1) used = true;
                if (used) slot++;
            } while (used && slot < 8);
            NetworkObject pawn = UnityEngine.Object.Instantiate(_profile.PlayerPrefab.GetComponent<NetworkObject>(), new Vector3(slot * 2 - 7, 0, 0), Quaternion.identity);
            SceneManager.MoveGameObjectToScene(pawn.gameObject, _manager.gameObject.scene);
            _manager.ServerManager.Spawn(pawn, connection); _manager.SceneManager.AddOwnerToDefaultScene(pawn); admission.Spawned = true;
            _manager.ServerManager.Broadcast(connection, new CoopWelcome { Protocol = 1 }, true, Channel.Reliable); PublishSnapshot();
        }
        /// <summary>Reports connected only after the host acknowledges admission and spawning.</summary>
        private void ReceiveWelcome(CoopWelcome message, Channel channel)
        {
            if (State != COOP_SESSION_STATE.STARTING_HOST && State != COOP_SESSION_STATE.JOINING) return;
            if (message.Protocol != 1) { Fail("Host admission protocol is unsupported."); return; }
            SetState(_hostRequested ? COOP_SESSION_STATE.HOSTING : COOP_SESSION_STATE.CONNECTED, _hostRequested ? "Hosting. Local player admitted; remote players may join." : "Connected. Host owns authoritative gameplay.");
        }
        /// <summary>Releases departed admission records and updates safe player counts.</summary>
        private void RemoteState(NetworkConnection connection, RemoteConnectionStateArgs arguments)
        { if (arguments.ConnectionState == RemoteConnectionState.Stopped) { _admissions.Remove(connection); PublishSnapshot(); } }
        /// <summary>Records only actual bounded FishNet round-trip observations.</summary>
        private void RecordRoundTripTime(long milliseconds) { if (milliseconds >= 0 && milliseconds <= 600000) _latency.Record(milliseconds); }
        /// <summary>Counts server-delivered segments, excluding native headers and retransmissions.</summary>
        private void ServerReceived(ServerReceivedDataArgs arguments) { ServerReceivedBytes += (ulong)arguments.Data.Count; ServerReceivedPackets++; MaximumReceivedPacketBytes = Math.Max(MaximumReceivedPacketBytes, arguments.Data.Count); }
        /// <summary>Counts client-delivered segments without presenting them as wire bandwidth.</summary>
        private void ClientReceived(ClientReceivedDataArgs arguments) { ClientReceivedBytes += (ulong)arguments.Data.Count; ClientReceivedPackets++; MaximumReceivedPacketBytes = Math.Max(MaximumReceivedPacketBytes, arguments.Data.Count); }
        /// <summary>Retains protocol failures in the owning session's status.</summary>
        private void ConnectionFailed(string reason) { if (!_closing && !_disposed) Fail(reason); }
        /// <summary>Pumps required native callbacks and bounded admission deadlines on the engine's main thread.</summary>
        internal void Poll()
        {
            if (_disposed || !_manager || _closing) return;
            try { _runtime.Tick(); } catch (Exception error) { Fail(error.GetBaseException().Message); return; }
            if ((State == COOP_SESSION_STATE.STARTING_HOST || State == COOP_SESSION_STATE.JOINING) && Time.realtimeSinceStartupAsDouble > _deadline) { Fail("Admission timed out after 15 seconds. Check compatibility, capacity and transport."); return; }
            _expired.Clear();
            foreach (var pair in _admissions) if (!pair.Value.Spawned && Time.realtimeSinceStartupAsDouble > pair.Value.Deadline) _expired.Add(pair.Key);
            foreach (var connection in _expired) { connection.Disconnect(true); _admissions.Remove(connection); }
        }
        /// <summary>Detaches cooperative callbacks before native withdrawal destroys the manager.</summary>
        private void NativeWithdrawn()
        {
            if (_closing || _disposed) return;
            Unsubscribe(); _manager.GetComponent<MultiplayerNetworkDriver>()?.Release();
            _diagnosticsRegistration?.Dispose(); _diagnosticsRegistration = null; _backendRegistration?.Dispose(); _backendRegistration = null;
            _manager = null; Connection = null; _admissions.Clear(); _latency.Clear();
            SetState(COOP_SESSION_STATE.FAILED, "Native owner stopped. Start a fresh supported session before retrying.");
        }
        /// <summary>Releases the shared runtime and registrations while preserving profiles and saved settings.</summary>
        private void CloseSession()
        {
            if (_closing) return; _closing = true;
            try
            {
                Unsubscribe(); if (_manager) _manager.GetComponent<MultiplayerNetworkDriver>()?.Release();
                try { _runtime?.Dispose(); } catch (Exception error) { CleanupFailure = error.GetBaseException().Message; }
                _runtime = null; _manager = null; Connection = null;
                _diagnosticsRegistration?.Dispose(); _diagnosticsRegistration = null; _backendRegistration?.Dispose(); _backendRegistration = null;
                if (_templates) UnityEngine.Object.Destroy(_templates); _templates = null;
                _admissions.Clear(); _latency.Clear(); _hostRequested = _clientRequested = false;
            }
            finally { _closing = false; }
        }
        /// <summary>Leaves explicitly; a hosting player's departure ends the session for everyone.</summary>
        public void Leave()
        {
            if (_disposed) return;
            SetState(COOP_SESSION_STATE.LEAVING, "Leaving session…"); CloseSession();
            SetState(CleanupFailure.Length == 0 ? COOP_SESSION_STATE.IDLE : COOP_SESSION_STATE.FAILED, CleanupFailure.Length == 0 ? "Left session. Ready for Host or Join." : "Cleanup failed: " + CleanupFailure);
        }
        /// <summary>Disposes this backend when God's unified Multiplayer lifecycle disables it.</summary>
        public void Stop() => Dispose();
        /// <summary>Unwinds a failed connection and retains its independent failure reason.</summary>
        private void Fail(string reason) { CloseSession(); SetState(COOP_SESSION_STATE.FAILED, reason + (CleanupFailure.Length == 0 ? "" : "; cleanup: " + CleanupFailure)); }
        /// <summary>Changes state before notifying safe snapshot observers.</summary>
        private void SetState(COOP_SESSION_STATE state, string result) { State = state; Result = result; PublishSnapshot(); }
        /// <summary>Shares actual cooperative readiness through the same God capability as general networking.</summary>
        private void PublishSnapshot()
        {
            var status = IsConnected ? MULTIPLAYER_STATUS.CONNECTED : State == COOP_SESSION_STATE.STARTING_HOST || State == COOP_SESSION_STATE.JOINING ? MULTIPLAYER_STATUS.CONNECTING : State == COOP_SESSION_STATE.FAILED ? MULTIPLAYER_STATUS.FAILED : MULTIPLAYER_STATUS.DISCONNECTED;
            var role = _hostRequested ? MULTIPLAYER_ROLE.HOST : _clientRequested ? MULTIPLAYER_ROLE.CLIENT : MULTIPLAYER_ROLE.NONE;
            int local = _manager && _manager.ClientManager.Connection != null ? Math.Max(0, _manager.ClientManager.Connection.ClientId) : 0;
            var next = new MultiplayerSessionSnapshot(true, status, role, _settings.steamNetworking ? MULTIPLAYER_TRANSPORT.STEAM : MULTIPLAYER_TRANSPORT.DIRECT_UDP, local, 0,
                Math.Min(_configuration.maximumPlayers, _hostRequested ? AdmittedPlayers : IsConnected ? 1 : 0), _configuration.maximumPlayers, 1, _fingerprint.ToString("x8", CultureInfo.InvariantCulture), Result);
            if (_snapshot.Equals(next)) return; _snapshot = next;
            if (Changed == null) return;
            foreach (Action<MultiplayerSessionSnapshot> observer in Changed.GetInvocationList())
                try { observer(next); } catch (Exception error) { if (ForgeLog.CaptureAvailable) ForgeLog.Exception(error, null, "Multiplayer"); }
        }
        /// <summary>Disposes callbacks, sockets, observations and registrations idempotently.</summary>
        public void Dispose()
        {
            if (_disposed) return; _disposed = true; CloseSession();
            SetState(COOP_SESSION_STATE.DISPOSED, CleanupFailure.Length == 0 ? "Multiplayer cooperative session stopped." : "Cleanup failed: " + CleanupFailure); Changed = null;
        }
    }
}
