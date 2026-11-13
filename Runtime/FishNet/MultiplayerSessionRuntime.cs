// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;
using FishNet.Managing;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Geurts.GameForge.Multiplayer.FishNet
{
    /// <summary>Reusable owner of one game's configured manager, protocol connection, lobby callbacks and Steam lease.</summary>
    /// <remarks>Help: capture God-managed settings and an authored configuration in the retained bootstrap. Construction is passive. Begin explicitly, create a directory only in Steam mode, then create a connection with your own session identity and operation table. Tick during pending lobby operations. Own game adapters here and dispose when leaving or disabling the module.</remarks>
    public sealed class MultiplayerSessionRuntime : IDisposable
    {
        private readonly MultiplayerNetworkConfiguration _configuration;
        private readonly MultiplayerSettings _settings;
        private readonly int _maximumPlayers;
        private readonly List<IDisposable> _resources = new List<IDisposable>();
        private MultiplayerSteamSession _native;
        private bool _begun, _disposed, _withdrawn;
        public NetworkManager Manager { get; private set; }
        public ulong UserId => _native?.UserId ?? 0;
        public bool IsNativeOwner => _native?.IsNativeOwner == true;
        /// <summary>Captures immutable launch defaults without starting a socket or native SDK.</summary>
        public MultiplayerSessionRuntime(MultiplayerNetworkConfiguration configuration, MultiplayerSettings settings, int maximumPlayers = 16)
        {
            _configuration = configuration ? configuration : throw new ArgumentNullException(nameof(configuration));
            _settings = settings?.Copy() ?? throw new ArgumentNullException(nameof(settings));
            if (_settings.Validate().Length > 0) throw new ArgumentException(_settings.Validate());
            if (maximumPlayers < 2 || maximumPlayers > 64) throw new ArgumentOutOfRangeException(nameof(maximumPlayers));
            _maximumPlayers = maximumPlayers;
        }
        /// <summary>Acquires native services only in explicitly configured Steam mode.</summary>
        public void Begin()
        {
            RequireUsable(); if (_begun) return;
            if (_settings.steamNetworking)
            {
                _native = new MultiplayerSteamSession(_settings.steamAppId);
                _native.Own(new ResourceLifetime(this));
            }
            _begun = true;
        }
        /// <summary>Creates an exactly filtered lobby directory for the caller's game and compatibility identity.</summary>
        public MultiplayerSteamLobbies CreateLobbyDirectory(string gameId, string compatibility)
        {
            RequireUsable(); Begin();
            if (_native == null) throw new InvalidOperationException("Local development uses direct connection addresses, not Steam discovery.");
            return Own(new MultiplayerSteamLobbies(gameId, compatibility));
        }
        /// <summary>Creates the one configured connection; games retain serialization, admission and gameplay authority.</summary>
        public MultiplayerConnection CreateConnection(Scene ownershipScene, ulong session, MultiplayerProtocolContract protocol, Func<int, bool> admission = null)
        {
            RequireUsable(); if (protocol == null) throw new ArgumentNullException(nameof(protocol));
            if (session == 0) throw new ArgumentOutOfRangeException(nameof(session));
            Begin(); if (Manager) throw new InvalidOperationException("This runtime already owns a manager.");
            Manager = _configuration.CreateManager(ownershipScene, _settings, _maximumPlayers);
            try { return Own(new MultiplayerConnection(Manager, session, protocol, admission)); }
            catch { UnityEngine.Object.Destroy(Manager.gameObject); Manager = null; throw; }
        }
        /// <summary>Binds game-owned adapters to the same lifetime, closing them before native shutdown.</summary>
        public T Own<T>(T resource) where T : IDisposable
        {
            RequireUsable(); if (resource == null) throw new ArgumentNullException(nameof(resource));
            _resources.Add(resource); return resource;
        }
        /// <summary>Pumps the shared owner once per frame and surfaces provider withdrawal.</summary>
        public void Tick() { RequireUsable(); _native?.Tick(); }
        /// <summary>Rejects reuse after disposal or provider withdrawal.</summary>
        private void RequireUsable()
        {
            if (_disposed) throw new ObjectDisposedException(nameof(MultiplayerSessionRuntime));
            if (_withdrawn) throw new InvalidOperationException("The native owner stopped. Create a new session after reconnecting.");
        }
        /// <summary>Closes every adapter and connection before its manager, preserving failures.</summary>
        private void CloseResources()
        {
            var resources = _resources.ToArray(); _resources.Clear(); var failures = new List<Exception>();
            for (int index = resources.Length - 1; index >= 0; index--) try { resources[index].Dispose(); } catch (Exception error) { failures.Add(error); }
            if (Manager) { UnityEngine.Object.Destroy(Manager.gameObject); Manager = null; }
            if (failures.Count > 0) throw new AggregateException("Multiplayer resource cleanup failed.", failures);
        }
        /// <summary>Withdraws this runtime's dependent resources while the provider is still initialized.</summary>
        private sealed class ResourceLifetime : IDisposable
        {
            private MultiplayerSessionRuntime _runtime;
            /// <summary>Retains the managed runtime until its native lease ends.</summary>
            internal ResourceLifetime(MultiplayerSessionRuntime runtime) { _runtime = runtime; }
            /// <summary>Invalidates the runtime before disposing its callback and transport owners.</summary>
            public void Dispose() { var runtime = _runtime; _runtime = null; if (runtime == null) return; runtime._withdrawn = true; runtime.CloseResources(); }
        }
        /// <summary>Closes connections and callbacks before releasing the shared native lease.</summary>
        public void Dispose()
        {
            if (_disposed) return; _disposed = true;
            try { CloseResources(); } finally { var native = _native; _native = null; native?.Dispose(); }
        }
    }
}
