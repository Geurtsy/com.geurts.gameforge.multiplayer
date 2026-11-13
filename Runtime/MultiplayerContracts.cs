// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;

namespace Geurts.GameForge.Multiplayer
{
    /// <summary>Describes the local authority role in a multiplayer session.</summary>
    public enum MULTIPLAYER_ROLE
    {
        NONE,
        HOST,
        CLIENT
    }

    /// <summary>Identifies the transport family without exposing a transport SDK.</summary>
    public enum MULTIPLAYER_TRANSPORT
    {
        UNKNOWN,
        DIRECT_TCP,
        RELAY,
        STEAM,
        DIRECT_UDP
    }

    /// <summary>Describes the lifecycle state observed from a multiplayer backend.</summary>
    public enum MULTIPLAYER_STATUS
    {
        UNAVAILABLE,
        DISCONNECTED,
        CONNECTING,
        CONNECTED,
        FAILED
    }

    /// <summary>Immutable, safe-to-display multiplayer state supplied by a consuming project.</summary>
    public sealed class MultiplayerSessionSnapshot : IEquatable<MultiplayerSessionSnapshot>
    {
        /// <summary>Creates a validated snapshot without retaining transport-specific objects or secrets.</summary>
        /// <param name="isAvailable">Whether a project-owned multiplayer backend is attached.</param>
        /// <param name="status">The backend lifecycle status.</param>
        /// <param name="role">The local host or client role.</param>
        /// <param name="transport">The transport family reported by the backend.</param>
        /// <param name="localPlayerId">The local authority-assigned player identity, or zero when unknown.</param>
        /// <param name="hostPlayerId">The authority player's identity, or zero when unknown.</param>
        /// <param name="playerCount">The number of currently known party members.</param>
        /// <param name="maximumPlayers">The backend's supported party capacity, or zero when unknown.</param>
        /// <param name="protocolVersion">The compatibility protocol number, or zero when unknown.</param>
        /// <param name="contentDigest">A non-secret content compatibility digest, or an empty string when unavailable.</param>
        /// <param name="statusMessage">A concise user-safe status message.</param>
        public MultiplayerSessionSnapshot(
            bool isAvailable,
            MULTIPLAYER_STATUS status,
            MULTIPLAYER_ROLE role,
            MULTIPLAYER_TRANSPORT transport,
            int localPlayerId,
            int hostPlayerId,
            int playerCount,
            int maximumPlayers,
            int protocolVersion,
            string contentDigest,
            string statusMessage)
        {
            if (localPlayerId < 0) throw new ArgumentOutOfRangeException(nameof(localPlayerId));
            if (hostPlayerId < 0) throw new ArgumentOutOfRangeException(nameof(hostPlayerId));
            if (playerCount < 0) throw new ArgumentOutOfRangeException(nameof(playerCount));
            if (maximumPlayers < 0) throw new ArgumentOutOfRangeException(nameof(maximumPlayers));
            if (maximumPlayers > 0 && playerCount > maximumPlayers) throw new ArgumentOutOfRangeException(nameof(playerCount));
            IsAvailable = isAvailable;
            Status = status;
            Role = role;
            Transport = transport;
            LocalPlayerId = localPlayerId;
            HostPlayerId = hostPlayerId;
            PlayerCount = playerCount;
            MaximumPlayers = maximumPlayers;
            ProtocolVersion = protocolVersion;
            ContentDigest = contentDigest ?? string.Empty;
            StatusMessage = statusMessage ?? string.Empty;
        }

        /// <summary>Whether an integration backend is installed and attached.</summary>
        public bool IsAvailable { get; }

        /// <summary>Current backend lifecycle state.</summary>
        public MULTIPLAYER_STATUS Status { get; }

        /// <summary>Current local authority role.</summary>
        public MULTIPLAYER_ROLE Role { get; }

        /// <summary>Transport family reported by the consuming project.</summary>
        public MULTIPLAYER_TRANSPORT Transport { get; }

        /// <summary>Authority-assigned local player identity, or zero when unknown.</summary>
        public int LocalPlayerId { get; }

        /// <summary>Authority-assigned host identity, or zero when unknown.</summary>
        public int HostPlayerId { get; }

        /// <summary>Number of currently known party members.</summary>
        public int PlayerCount { get; }

        /// <summary>Supported party capacity, or zero when unknown.</summary>
        public int MaximumPlayers { get; }

        /// <summary>Compatibility protocol number, or zero when unknown.</summary>
        public int ProtocolVersion { get; }

        /// <summary>Non-secret content compatibility digest, or an empty string when unavailable.</summary>
        public string ContentDigest { get; }

        /// <summary>User-safe status text supplied by the consuming project.</summary>
        public string StatusMessage { get; }

        /// <summary>Whether the snapshot represents an authoritative host.</summary>
        public bool IsAuthoritativeHost => Role == MULTIPLAYER_ROLE.HOST;

        /// <summary>Creates the standard state used when no consuming backend is attached.</summary>
        /// <param name="message">The explanation shown to diagnostics or UI consumers.</param>
        /// <returns>An unavailable snapshot with no player or transport identity.</returns>
        public static MultiplayerSessionSnapshot Unavailable(string message)
        {
            return new MultiplayerSessionSnapshot(
                false,
                MULTIPLAYER_STATUS.UNAVAILABLE,
                MULTIPLAYER_ROLE.NONE,
                MULTIPLAYER_TRANSPORT.UNKNOWN,
                0,
                0,
                0,
                0,
                0,
                string.Empty,
                message);
        }

        /// <summary>Compares every exposed state value.</summary>
        /// <param name="other">The snapshot to compare.</param>
        /// <returns>True when both snapshots describe the same state.</returns>
        public bool Equals(MultiplayerSessionSnapshot other)
        {
            return other != null &&
                IsAvailable == other.IsAvailable &&
                Status == other.Status &&
                Role == other.Role &&
                Transport == other.Transport &&
                LocalPlayerId == other.LocalPlayerId &&
                HostPlayerId == other.HostPlayerId &&
                PlayerCount == other.PlayerCount &&
                MaximumPlayers == other.MaximumPlayers &&
                ProtocolVersion == other.ProtocolVersion &&
                string.Equals(ContentDigest, other.ContentDigest, StringComparison.Ordinal) &&
                string.Equals(StatusMessage, other.StatusMessage, StringComparison.Ordinal);
        }

        /// <summary>Compares this snapshot with another object.</summary>
        /// <param name="obj">The object to compare.</param>
        /// <returns>True when the object is an equal snapshot.</returns>
        public override bool Equals(object obj) => Equals(obj as MultiplayerSessionSnapshot);

        /// <summary>Returns a stable hash for the immutable snapshot values.</summary>
        /// <returns>The snapshot hash code.</returns>
        public override int GetHashCode()
        {
            unchecked
            {
                int hash = IsAvailable ? 1 : 0;
                hash = hash * 31 + (int)Status;
                hash = hash * 31 + (int)Role;
                hash = hash * 31 + (int)Transport;
                hash = hash * 31 + LocalPlayerId;
                hash = hash * 31 + HostPlayerId;
                hash = hash * 31 + PlayerCount;
                hash = hash * 31 + MaximumPlayers;
                hash = hash * 31 + ProtocolVersion;
                hash = hash * 31 + ContentDigest.GetHashCode();
                hash = hash * 31 + StatusMessage.GetHashCode();
                return hash;
            }
        }
    }

    /// <summary>Project-owned multiplayer backend contract with no FishNet, NGO or Steam SDK dependency.</summary>
    public interface IGameForgeMultiplayerBackend
    {
        /// <summary>Stable consuming-project backend identity.</summary>
        string BackendId { get; }

        /// <summary>Most recent validated session state.</summary>
        MultiplayerSessionSnapshot Snapshot { get; }

        /// <summary>Raised when the backend's public snapshot changes.</summary>
        event Action<MultiplayerSessionSnapshot> Changed;
    }

    /// <summary>Game Forge capability consumed by UI, diagnostics and other optional bricks.</summary>
    public interface IGameForgeMultiplayerService
    {
        /// <summary>Gets an independent copy of God-managed defaults captured when the module started.</summary>
        MultiplayerSettings Configuration { get; }
        /// <summary>Most recent session state from the currently registered backend.</summary>
        MultiplayerSessionSnapshot Snapshot { get; }

        /// <summary>Raised when the current backend state changes.</summary>
        event Action<MultiplayerSessionSnapshot> Changed;
    }

    /// <summary>Optional integration lifetime released when the Multiplayer brick stops.</summary>
    public interface IGameForgeMultiplayerLifetimeBackend
    {
        /// <summary>Stops the integration's connections while preserving reusable project configuration.</summary>
        void Stop();
    }

    /// <summary>Owns the single active project backend registration without owning its network resources.</summary>
    public static class MultiplayerBackendRegistry
    {
        private static IGameForgeMultiplayerBackend _current;

        /// <summary>The currently registered backend, or null when no project integration is attached.</summary>
        public static IGameForgeMultiplayerBackend Current => _current;

        /// <summary>Raised when a backend is registered or removed.</summary>
        public static event Action<IGameForgeMultiplayerBackend> Changed;

        /// <summary>Registers one backend and returns its idempotent registration lease.</summary>
        /// <param name="backend">The project-owned backend to expose to the Game Forge service.</param>
        /// <returns>A lease that removes this exact backend without disposing project-owned resources.</returns>
        public static IDisposable Register(IGameForgeMultiplayerBackend backend)
        {
            if (backend == null) throw new ArgumentNullException(nameof(backend));
            if (string.IsNullOrWhiteSpace(backend.BackendId)) throw new ArgumentException("BackendId is required.", nameof(backend));
            if (backend.Snapshot == null) throw new ArgumentException("A backend must provide an initial snapshot.", nameof(backend));
            if (_current != null) throw new InvalidOperationException("Only one multiplayer backend may be registered at a time.");
            _current = backend;
            NotifyChanged(backend);
            return new Registration(backend);
        }

        /// <summary>Withdraws only the exact backend that owns this registration.</summary>
        private static void Unregister(IGameForgeMultiplayerBackend backend)
        {
            if (!ReferenceEquals(_current, backend)) return;
            _current = null;
            NotifyChanged(null);
        }

        /// <summary>Notifies independent observers without allowing one failure to suppress the rest.</summary>
        private static void NotifyChanged(IGameForgeMultiplayerBackend backend)
        {
            Action<IGameForgeMultiplayerBackend> listeners = Changed;
            if (listeners == null) return;
            foreach (Action<IGameForgeMultiplayerBackend> listener in listeners.GetInvocationList())
            {
                try { listener(backend); }
                catch (Exception error) { Geurts.GameForge.God.GodLog.Warning("Multiplayer backend observer failed: " + error.Message); }
            }
        }

        /// <summary>Owns withdrawal of one backend without owning its project resources.</summary>
        private sealed class Registration : IDisposable
        {
            private IGameForgeMultiplayerBackend _backend;

            /// <summary>Captures the exact registered backend.</summary>
            public Registration(IGameForgeMultiplayerBackend backend) { _backend = backend; }

            /// <summary>Withdraws the backend at most once.</summary>
            public void Dispose()
            {
                IGameForgeMultiplayerBackend backend = _backend;
                _backend = null;
                if (backend != null) Unregister(backend);
            }
        }
    }

    /// <summary>Bridges the registered backend into God's scoped capability lifecycle.</summary>
    internal sealed class MultiplayerService : IGameForgeMultiplayerService, IDisposable
    {
        private IGameForgeMultiplayerBackend _backend;
        private MultiplayerSessionSnapshot _snapshot = MultiplayerSessionSnapshot.Unavailable("No multiplayer backend is registered.");
        private bool _disposed;
        private readonly MultiplayerSettings _configuration;

        /// <summary>Creates a service bound to the current and future backend registrations.</summary>
        public MultiplayerService() : this(new MultiplayerSettings()) { }

        /// <summary>Captures God-managed defaults and binds the current backend.</summary>
        public MultiplayerService(MultiplayerSettings configuration)
        {
            _configuration = (configuration ?? new MultiplayerSettings()).Copy();
            MultiplayerBackendRegistry.Changed += HandleBackendChanged;
            Bind(MultiplayerBackendRegistry.Current);
        }

        /// <summary>Gets the latest normalized backend state.</summary>
        public MultiplayerSessionSnapshot Snapshot => _snapshot;
        public MultiplayerSettings Configuration => _configuration.Copy();

        /// <summary>Raised when the normalized backend state changes.</summary>
        public event Action<MultiplayerSessionSnapshot> Changed;

        /// <summary>Observes the newly registered project backend.</summary>
        private void HandleBackendChanged(IGameForgeMultiplayerBackend backend) { Bind(backend); }

        /// <summary>Releases previous observations before attaching the next backend.</summary>
        private void Bind(IGameForgeMultiplayerBackend backend)
        {
            if (_disposed || ReferenceEquals(_backend, backend)) return;
            if (_backend != null) _backend.Changed -= HandleBackendSnapshotChanged;
            _backend = backend;
            if (_backend != null) _backend.Changed += HandleBackendSnapshotChanged;
            SetSnapshot(_backend == null ? MultiplayerSessionSnapshot.Unavailable("No multiplayer backend is registered.") : _backend.Snapshot);
        }

        /// <summary>Normalizes a changed project observation.</summary>
        private void HandleBackendSnapshotChanged(MultiplayerSessionSnapshot snapshot) { SetSnapshot(snapshot); }

        /// <summary>Publishes only changed safe state to independent observers.</summary>
        private void SetSnapshot(MultiplayerSessionSnapshot snapshot)
        {
            MultiplayerSessionSnapshot normalized = snapshot ?? MultiplayerSessionSnapshot.Unavailable("The multiplayer backend returned no state.");
            if (_snapshot.Equals(normalized)) return;
            _snapshot = normalized;
            Action<MultiplayerSessionSnapshot> listeners = Changed;
            if (listeners == null) return;
            foreach (Action<MultiplayerSessionSnapshot> listener in listeners.GetInvocationList())
            {
                try { listener(_snapshot); }
                catch (Exception error) { Geurts.GameForge.God.GodLog.Warning("Multiplayer service observer failed: " + error.Message); }
            }
        }

        /// <summary>Stops the active backend and releases observations even when project shutdown fails.</summary>
        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            MultiplayerBackendRegistry.Changed -= HandleBackendChanged;
            if (_backend != null) _backend.Changed -= HandleBackendSnapshotChanged;
            try { if (_backend is IGameForgeMultiplayerLifetimeBackend lifetime) lifetime.Stop(); }
            finally { _backend = null; Changed = null; _snapshot = MultiplayerSessionSnapshot.Unavailable("Multiplayer is stopped."); }
        }
    }
}
