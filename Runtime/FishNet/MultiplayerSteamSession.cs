// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Globalization;
using Geurts.GameForge.God;
using Steamworks;
using UnityEngine;

namespace Geurts.GameForge.Multiplayer.FishNet
{
    /// <summary>Acquires the shared Steam owner, or initializes a reserved module-owned session when none exists.</summary>
    /// <remarks>Help: acquire only for STEAM mode. Configure the matching Steam launch/AppID context first. Dispose network connections and lobby callbacks before disposing this owner.</remarks>
    public sealed class MultiplayerSteamSession : IDisposable
    {
        private static readonly HashSet<MultiplayerSteamSession> _sessions = new HashSet<MultiplayerSteamSession>();
        private ForgeNativeSessionLease _lease;
        private bool _disposed;
        public bool IsNativeOwner => _lease?.IsOwner == true;
        public ulong UserId => _lease?.Available == true && ulong.TryParse(_lease.Context.AccountId, out ulong id) ? id : 0;

        /// <summary>Initializes native Steam once after validating activation and known provider ownership.</summary>
        public MultiplayerSteamSession(uint expectedAppId) : this(expectedAppId, SteamAPI.Init, () => SteamUtils.GetAppID().m_AppId,
            () => SteamUser.BLoggedOn() ? SteamUser.GetSteamID().m_SteamID : 0, SteamAPI.RunCallbacks, SteamAPI.Shutdown, AcquireGuard) { }

        /// <summary>Separates native calls from lifetime validation so failure paths can be tested without Steam.</summary>
        internal MultiplayerSteamSession(uint expectedAppId, Func<bool> initialize, Func<uint> appId, Func<ulong> identity,
            Action pump, Action shutdown, Func<IDisposable> acquireGuard, IForgeNativeSessionRegistry registry = null)
        {
            if (expectedAppId == 0) throw new InvalidOperationException("Configure a Steam AppID explicitly. Local development needs none.");
            registry ??= ForgeNativeSessions.RequireRegistry();
            try
            {
                if (!registry.TryAcquire("steam", expectedAppId.ToString(CultureInfo.InvariantCulture), out _lease))
                {
                    if (BrickHost.Current != null && BrickHost.Current.TryGet<IForgePlatformStatus>(out var platform) && platform.Snapshot.NativeSessionReady)
                        throw new InvalidOperationException("A legacy native Steam provider has no shared lease. Reconcile that owner before enabling networking.");
                    var source = new NativeSource(appId, identity, pump, shutdown, acquireGuard);
                    _lease = registry.Reserve("com.geurts.gameforge.multiplayer", "steam", expectedAppId.ToString(CultureInfo.InvariantCulture), source);
                    source.Start(initialize); _lease.Activate();
                }
                if (UserId == 0 || !_lease.Context.Connected) throw new InvalidOperationException("Sign into Steam before starting Steam multiplayer.");
                _sessions.Add(this); Application.quitting -= StopOwnedSession; Application.quitting += StopOwnedSession;
            }
            catch { Dispose(); throw; }
        }

        /// <summary>Pumps callbacks only while this native owner remains initialized.</summary>
        public void Tick()
        {
            if (_disposed) throw new ObjectDisposedException(nameof(MultiplayerSteamSession));
            _lease.Pump(Time.frameCount);
            if (!_lease.Context.Connected) throw new InvalidOperationException("Steam disconnected; reconnect multiplayer explicitly.");
        }

        /// <summary>Registers a dependent connection or callback owner for reverse-order shutdown before native Steam.</summary>
        public T Own<T>(T dependent) where T : IDisposable
        {
            if (_disposed) throw new ObjectDisposedException(nameof(MultiplayerSteamSession));
            if (dependent == null) throw new ArgumentNullException(nameof(dependent));
            return _lease.Own(dependent);
        }

        /// <summary>Closes the current native owner before application exit or an Editor assembly reload.</summary>
        public static void StopOwnedSession()
        {
            var failures = new List<Exception>();
            foreach (var session in Enumerable.ToArray(_sessions)) try { session.Dispose(); } catch (Exception error) { failures.Add(error); }
            if (failures.Count > 0) throw new AggregateException("Multiplayer Steam cleanup failed.", failures);
        }

        /// <summary>Claims the shared Steam process marker until the Editor shuts its owned session down cleanly.</summary>
        private static IDisposable AcquireGuard()
        {
            if ((Application.platform != RuntimePlatform.WindowsEditor && Application.platform != RuntimePlatform.WindowsPlayer) || IntPtr.Size != 8)
                throw new PlatformNotSupportedException("Native Steam tests support Windows x64 only.");
            // Bind Enumerable directly: extension lookup also inspects Unity's incompatible Immutable overloads.
            if (Enumerable.Any(UnityEngine.Assemblies.CurrentAssemblies.GetLoadedAssemblies(), assembly => assembly.GetType("SteamManager", false) != null))
                throw new InvalidOperationException("Reconcile the existing SteamManager before enabling Multiplayer native Steam.");
            using var process = System.Diagnostics.Process.GetCurrentProcess();
            string directory = Path.Combine(Path.GetTempPath(), "geurts_steam_attempts");
            if (Directory.Exists(directory) && (File.GetAttributes(directory) & FileAttributes.ReparsePoint) != 0) throw new IOException("Steam guard storage must be a regular directory.");
            Directory.CreateDirectory(directory);
            string path = Path.Combine(directory, process.Id + "_" + process.StartTime.ToUniversalTime().Ticks + ".attempt");
            var sharing = Application.platform == RuntimePlatform.WindowsEditor
                ? FileShare.Read | FileShare.Delete : FileShare.Read;
            try { return new FileStream(path, FileMode.CreateNew, FileAccess.Write, sharing); }
            catch (IOException error) { throw new InvalidOperationException("A Steam attempt already belongs to this process. Use a fresh Editor/player process for another native test.", error); }
        }

        /// <summary>Shuts down only this successfully initialized native session.</summary>
        public void Dispose()
        {
            if (_disposed) return; _disposed = true;
            _sessions.Remove(this); if (_sessions.Count == 0) Application.quitting -= StopOwnedSession;
            try { _lease?.Dispose(); } finally { _lease = null; }
        }

        /// <summary>Owns native calls only when Multiplayer acquired the initial reservation.</summary>
        private sealed class NativeSource : IForgeNativeSessionSource
        {
            private readonly Func<uint> _appId;
            private readonly Func<ulong> _identity;
            private readonly Action _pump, _shutdown;
            private readonly Func<IDisposable> _acquireGuard;
            private IDisposable _guard;
            private bool _initialized, _disposed;
            private uint _observedApplication;
            private ulong _observedAccount;
            public ForgeNativeSessionContext Context { get; private set; }
            /// <summary>Captures passive SDK delegates without invoking native code.</summary>
            internal NativeSource(Func<uint> appId, Func<ulong> identity, Action pump, Action shutdown, Func<IDisposable> acquireGuard)
            { _appId = appId; _identity = identity; _pump = pump; _shutdown = shutdown; _acquireGuard = acquireGuard; }
            /// <summary>Initializes only after God accepted this module's native reservation.</summary>
            internal void Start(Func<bool> initialize)
            {
                _guard = _acquireGuard();
                if (!initialize()) throw new InvalidOperationException("Steam initialization failed in the configured launch context.");
                _initialized = true; Observe();
            }
            /// <summary>Caches current native identity; a changed identity revokes every lease in God.</summary>
            private void Observe()
            {
                ulong identity = _identity();
                if (identity == 0) throw new InvalidOperationException("Steam has no signed-in account identity.");
                uint application = _appId();
                if (Context != null && _observedApplication == application && _observedAccount == identity) return;
                _observedApplication = application; _observedAccount = identity;
                Context = new ForgeNativeSessionContext("steam", application.ToString(CultureInfo.InvariantCulture), identity.ToString(CultureInfo.InvariantCulture), true);
            }
            /// <summary>Pumps the native callback dispatcher once for all shared consumers.</summary>
            public void Pump() { if (_disposed) throw new ObjectDisposedException(nameof(NativeSource)); _pump(); Observe(); }
            /// <summary>Releases an initialized SDK after every consumer's dependent resources.</summary>
            public void Dispose()
            {
                if (_disposed) return; _disposed = true; Context = null;
                try
                {
                    if (!_initialized) return;
                    _shutdown();
                    // Retire our marker while its handle is still open and only after a successful native shutdown.
                    if (Application.platform == RuntimePlatform.WindowsEditor && _guard is FileStream attempt)
                        File.Delete(attempt.Name);
                }
                finally { _initialized = false; _guard?.Dispose(); _guard = null; }
            }
        }
    }
}
