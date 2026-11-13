// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;
using FishNet.Managing;
using FishNet.Transporting;
using Geurts.GameForge.God;
using Sirenix.OdinInspector;
using UnityEngine;
using UnityEngine.Events;

namespace Geurts.GameForge.Multiplayer.FishNet
{
    /// <summary>Provides explicit no-code Host, Join and Stop actions over the same reusable runtime and God-managed transport settings.</summary>
    /// <remarks>Place one controller in the retained bootstrap. Opening or enabling it starts no networking. Game-specific replication, admission and permissions remain game-owned FishNet behavior or protocol adapters.</remarks>
    [AddComponentMenu("Geurts Game Forge/Multiplayer/Session Controller"), DisallowMultipleComponent]
    public sealed class MultiplayerSessionController : MonoBehaviour, IGameForgeMultiplayerBackend, IGameForgeMultiplayerLifetimeBackend
    {
        [SerializeField, Required, ForgeSection("Connection"), BoxGroup("Connection/Values", false), Tooltip("Authored inactive local and Steam manager templates.")]
        private MultiplayerNetworkConfiguration _configuration;
        [SerializeField, Required, ForgeSection("Connection"), BoxGroup("Connection/Values", false), Tooltip("Operation rules shared by all peers; game authorization remains separate.")]
        private MultiplayerProtocolDefinition _protocol;
        [SerializeField, ForgeSection("Connection"), BoxGroup("Connection/Values", false), Tooltip("Matching nonzero wire session identity chosen by the game, not a Steam AppID.")]
        private ulong _sessionIdentity = 1;
        [SerializeField, ForgeSection("Connection"), BoxGroup("Connection/Values", false), Tooltip("Host loopback/LAN address in local mode, or the host Steam identity in Steam mode.")]
        private string _remoteAddress = "127.0.0.1";
        [SerializeField, ForgeSection("Connection"), BoxGroup("Connection/Values", false), MinValue(2), MaxValue(64), Tooltip("Total supported players, including the hosting player's local client.")]
        private int _maximumPlayers = 6;
        [SerializeField, ForgeSection("Events"), BoxGroup("Events/Values", false), Tooltip("Raised after the local client authenticates; wire game presentation through the Inspector.")]
        private UnityEvent _connected = new UnityEvent();
        [SerializeField, ForgeSection("Events"), BoxGroup("Events/Values", false), Tooltip("Raised when a running or connecting session stops.")]
        private UnityEvent _disconnected = new UnityEvent();
        [SerializeField, ForgeSection("Events"), BoxGroup("Events/Values", false), Tooltip("Receives an actionable failure without silently selecting a different transport.")]
        private UnityEvent<string> _failed = new UnityEvent<string>();

        private MultiplayerSessionRuntime _runtime;
        private MultiplayerConnection _connection;
        private IDisposable _registration;
        private bool _hosting, _stopping, _localAuthenticated;
        private double _connectDeadline;
        private MULTIPLAYER_TRANSPORT _transport;
        private MultiplayerSessionSnapshot _snapshot = MultiplayerSessionSnapshot.Unavailable("Select Host or Join to start a session.");

        /// <summary>Identifies this built-in backend without replacing game-owned adapters.</summary>
        public string BackendId => "fishnet_session";
        /// <summary>Gets independently visible status, including failures when Diagnostics is absent.</summary>
        public MultiplayerSessionSnapshot Snapshot => _snapshot;
        /// <summary>Gets the live manager for supported game-specific FishNet extensions, or null while stopped.</summary>
        public NetworkManager Manager => _runtime?.Manager;
        /// <summary>Gets the bounded protocol connection for supported game-specific message adapters.</summary>
        public MultiplayerConnection Connection => _connection;
        /// <summary>Retains a presentation listener failure independently of optional Diagnostics capture.</summary>
        [ShowInInspector, ReadOnly, ForgeSection("Status")]
        public string ObserverFailure { get; private set; }
        /// <summary>Shows the actual session result beside the no-code controls.</summary>
        [ShowInInspector, ReadOnly, ForgeSection("Status")]
        public string StatusMessage => _snapshot.StatusMessage;
        /// <summary>Reports safe session observations through God's existing Multiplayer capability.</summary>
        public event Action<MultiplayerSessionSnapshot> Changed;

        /// <summary>Assigns reusable references and endpoint values before starting, using the same authoring validation.</summary>
        public void Configure(MultiplayerNetworkConfiguration configuration, MultiplayerProtocolDefinition protocol,
            ulong sessionIdentity = 1, string remoteAddress = "127.0.0.1", int maximumPlayers = 6)
        {
            if (_runtime != null) throw new InvalidOperationException("Stop the current session before configuring another.");
            _configuration = configuration; _protocol = protocol; _sessionIdentity = sessionIdentity;
            _remoteAddress = remoteAddress; _maximumPlayers = maximumPlayers;
        }

        /// <summary>Checks references and wire configuration without loading Steam, claiming a backend or modifying settings.</summary>
        public string ValidateConfiguration()
        {
            if (!_configuration) return "Assign a network configuration created through the Multiplayer window.";
            if (!_protocol) return "Assign a protocol definition shared by the host and clients.";
            string issue = _protocol.Validate();
            if (issue.Length > 0) return issue;
            if (_sessionIdentity == 0) return "Choose a matching nonzero session identity.";
            if (_maximumPlayers < 2 || _maximumPlayers > 64) return "Choose a player capacity between 2 and 64.";
            if (string.IsNullOrWhiteSpace(_remoteAddress) || _remoteAddress.Length > 256) return "Enter a bounded host address or Steam identity.";
            return string.Empty;
        }

        /// <summary>Starts the authoritative server and its local client after explicit user or game action.</summary>
        [Button, ForgeSection("Session"), BoxGroup("Session/Values", false)]
        public void Host() { StartSession(true); }

        /// <summary>Joins the selected host with the same configuration and protocol validation as the Host path.</summary>
        [Button, ForgeSection("Session"), BoxGroup("Session/Values", false)]
        public void Join() { StartSession(false); }

        /// <summary>Acquires the existing God service, owns all resources, then starts the explicitly selected transport.</summary>
        private void StartSession(bool hosting)
        {
            if (_runtime != null)
            {
                const string reason = "Stop the current session before starting another.";
                SetSnapshot(_snapshot.Status, reason); InvokeSafely(() => _failed.Invoke(reason)); return;
            }
            try
            {
                if (!Application.isPlaying || !isActiveAndEnabled) throw new InvalidOperationException("Enter Play Mode with an enabled bootstrap controller first.");
                string issue = ValidateConfiguration();
                if (issue.Length > 0) throw new InvalidOperationException(issue);
                if (BrickHost.Current == null || !BrickHost.Current.TryGet<IGameForgeMultiplayerService>(out var service))
                    throw new InvalidOperationException("Enable Multiplayer through the existing Game Forge God lifecycle first.");
                var ownership = ForgeBootstrap.RequireOwnershipScene();
                if (gameObject.scene != ownership) throw new InvalidOperationException("Place this controller in the retained bootstrap ownership scene.");
                var settings = service.Configuration;
                _hosting = hosting;
                _localAuthenticated = false;
                _transport = settings.steamNetworking ? MULTIPLAYER_TRANSPORT.STEAM : MULTIPLAYER_TRANSPORT.DIRECT_UDP;
                _connectDeadline = Time.realtimeSinceStartupAsDouble + 15;
                SetSnapshot(MULTIPLAYER_STATUS.CONNECTING, "Connecting using the selected transport.");
                _registration = MultiplayerBackendRegistry.Register(this);
                _runtime = new MultiplayerSessionRuntime(_configuration, settings, _maximumPlayers);
                _connection = _runtime.CreateConnection(ownership, _sessionIdentity, _protocol.CreateContract());
                _connection.PeerConnected += Connected;
                _connection.PeerDisconnected += Disconnected;
                _connection.Failed += ConnectionFailed;
                Manager.ServerManager.OnServerConnectionState += ServerState;
                Manager.ClientManager.OnClientConnectionState += ClientState;
                Manager.ClientManager.OnAuthenticated += LocalAuthenticated;
                bool started = hosting ? _connection.StartHost() : _connection.StartClient(_remoteAddress);
                if (!started) throw new InvalidOperationException("The selected transport refused startup. Review its configuration and prerequisites.");
            }
            catch (Exception error) { Fail(error.GetBaseException().Message, true); }
        }

        /// <summary>Pumps the native Steam owner at the required frame cadence and bounds connection startup.</summary>
        private void Update()
        {
            // This is an engine integration callback: native callbacks need one pump per frame.
            // God's shared frame token deduplicates the optional Steam brick's simultaneous pump.
            if (_runtime == null) return;
            try
            {
                _runtime.Tick();
                if (_snapshot.Status == MULTIPLAYER_STATUS.CONNECTING && Time.realtimeSinceStartupAsDouble > _connectDeadline)
                    Fail("Connection timed out. Check the selected host, transport and session context.", true);
            }
            catch (Exception error) { Fail(error.GetBaseException().Message, true); }
        }

        /// <summary>Updates admitted transport peers; this does not grant game-specific permissions.</summary>
        private void Connected(int peer, string identity)
        {
            if (_stopping || !_localAuthenticated) return;
            SetSnapshot(MULTIPLAYER_STATUS.CONNECTED, _hosting ? "Host running with its local client." : "Connected to the selected host.");
        }

        /// <summary>Reports readiness only after this executable's actual local client authenticates, including in Host mode.</summary>
        private void LocalAuthenticated()
        {
            if (_stopping || _localAuthenticated) return;
            _localAuthenticated = true;
            SetSnapshot(MULTIPLAYER_STATUS.CONNECTED, _hosting ? "Host running with its local client." : "Connected to the selected host.");
            InvokeSafely(() => _connected?.Invoke());
        }

        /// <summary>Retires clients on host loss and refreshes an authoritative host's remaining player count.</summary>
        private void Disconnected(int peer)
        {
            if (_stopping) return;
            if (!_hosting) { Fail("The host disconnected. Stop and explicitly join a new session.", true); return; }
            SetSnapshot(_snapshot.Status, "A client disconnected; the host remains running.");
        }

        /// <summary>Preserves transport failure details and unwinds owned state.</summary>
        private void ConnectionFailed(string reason) { if (!_stopping) Fail(reason, true); }

        /// <summary>Handles asynchronous server startup failure and server shutdown.</summary>
        private void ServerState(ServerConnectionStateArgs state)
        {
            if (!_stopping && _hosting && state.ConnectionState == LocalConnectionState.Stopped)
                Fail("The authoritative server stopped.", true);
        }

        /// <summary>Handles local host-client failure as well as remote-client failure.</summary>
        private void ClientState(ClientConnectionStateArgs state)
        {
            if (!_stopping && state.ConnectionState == LocalConnectionState.Stopped)
                Fail("The local client stopped or could not connect.", true);
        }

        /// <summary>Stops all owned resources and withdraws this exact backend while retaining authored references and defaults.</summary>
        [Button, ForgeSection("Session"), BoxGroup("Session/Values", false)]
        public void Stop()
        {
            if (_stopping) return;
            bool running = _runtime != null;
            _stopping = true;
            var failures = new List<Exception>();
            try
            {
                if (_connection != null)
                {
                    _connection.PeerConnected -= Connected; _connection.PeerDisconnected -= Disconnected; _connection.Failed -= ConnectionFailed;
                }
                if (Manager)
                {
                    Manager.ServerManager.OnServerConnectionState -= ServerState;
                    Manager.ClientManager.OnClientConnectionState -= ClientState;
                    Manager.ClientManager.OnAuthenticated -= LocalAuthenticated;
                }
                try { _runtime?.Dispose(); } catch (Exception error) { failures.Add(error); }
                _runtime = null; _connection = null; _localAuthenticated = false;
                try { _registration?.Dispose(); } catch (Exception error) { failures.Add(error); }
                _registration = null;
                SetSnapshot(MULTIPLAYER_STATUS.DISCONNECTED, "Stopped; configuration is retained.");
            }
            finally { _stopping = false; }
            if (running) InvokeSafely(() => _disconnected?.Invoke());
            if (failures.Count > 0) Fail(new AggregateException("Session cleanup failed.", failures).Message, false);
        }

        /// <summary>Closes acquired resources before publishing an independently visible failure.</summary>
        private void Fail(string reason, bool stop)
        {
            if (stop) Stop();
            SetSnapshot(MULTIPLAYER_STATUS.FAILED, reason);
            InvokeSafely(() => _failed.Invoke(reason));
            if (ForgeLog.CaptureAvailable) ForgeLog.Error(reason, FORGE_AUDIENCE.DEVELOPER, this, "Multiplayer");
        }

        /// <summary>Publishes only changed safe observations without letting a listener interrupt owned cleanup.</summary>
        private void SetSnapshot(MULTIPLAYER_STATUS status, string message)
        {
            int players = Manager && _hosting ? Manager.ServerManager.Clients.Count : status == MULTIPLAYER_STATUS.CONNECTED ? 1 : 0;
            int local = Manager && Manager.ClientManager.Connection != null ? Math.Max(0, Manager.ClientManager.Connection.ClientId) : 0;
            int capacity = Math.Max(2, Math.Min(64, _maximumPlayers));
            var role = status == MULTIPLAYER_STATUS.DISCONNECTED || status == MULTIPLAYER_STATUS.FAILED
                ? MULTIPLAYER_ROLE.NONE : _hosting ? MULTIPLAYER_ROLE.HOST : MULTIPLAYER_ROLE.CLIENT;
            var snapshot = new MultiplayerSessionSnapshot(true, status, role,
                _transport, local, 0, Math.Min(players, capacity), capacity, 1, string.Empty, message);
            if (_snapshot.Equals(snapshot)) return;
            _snapshot = snapshot;
            var listeners = Changed;
            if (listeners != null) foreach (Action<MultiplayerSessionSnapshot> listener in listeners.GetInvocationList()) InvokeSafely(() => listener(snapshot));
        }

        /// <summary>Preserves session lifecycle when a game presentation listener throws.</summary>
        private void InvokeSafely(Action callback)
        {
            try { callback(); }
            catch (Exception error)
            {
                ObserverFailure = error.GetBaseException().Message;
                if (ForgeLog.CaptureAvailable) ForgeLog.Exception(error, this, "Multiplayer");
            }
        }

        /// <summary>Releases connections when the component or its scene is disabled.</summary>
        private void OnDisable() { Stop(); }
    }
}
