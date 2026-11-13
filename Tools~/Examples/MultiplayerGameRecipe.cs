// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using Geurts.GameForge.God;

namespace Geurts.GameForge.Multiplayer.Examples
{
    /// <summary>Connects game-owned status presentation to the existing God capability without creating another lifecycle host.</summary>
    public sealed class GameMultiplayerStatusBinding : IDisposable
    {
        private readonly BrickRegistry _registry;
        private readonly Action<MultiplayerSessionSnapshot> _render;
        private Action _subscription;
        private IGameForgeMultiplayerService _service;
        private bool _disposed;

        /// <summary>Observes the available capability now and after disable/re-enable; the game owns this binding's lifetime.</summary>
        public GameMultiplayerStatusBinding(Action<MultiplayerSessionSnapshot> render)
        {
            _render = render ?? throw new ArgumentNullException(nameof(render));
            _registry = BrickHost.Current ?? throw new InvalidOperationException("Enter through the existing Forge bootstrap first.");
            _subscription = _registry.Subscribe<CapabilityChanged>(CapabilityChanged);
            try { Refresh(); } catch { Dispose(); throw; }
        }

        /// <summary>Rebinds only when the supported Multiplayer service arrives or is withdrawn.</summary>
        private void CapabilityChanged(CapabilityChanged change)
        { if (change.Contract == typeof(IGameForgeMultiplayerService)) Refresh(); }

        /// <summary>Releases the previous subscription and reports real unavailability instead of cached success.</summary>
        private void Refresh()
        {
            if (_disposed) return;
            if (_service != null) _service.Changed -= Render;
            _registry.TryGet(out _service);
            if (_service != null) _service.Changed += Render;
            Render(_service?.Snapshot ?? MultiplayerSessionSnapshot.Unavailable("Multiplayer is disabled or unavailable."));
        }

        /// <summary>Passes the safe observation to the caller's actual game presentation.</summary>
        private void Render(MultiplayerSessionSnapshot snapshot) { _render(snapshot); }

        /// <summary>Removes only this game's observation, without stopping a shared session or the God host.</summary>
        public void Dispose()
        {
            if (_disposed) return; _disposed = true;
            _subscription?.Invoke(); _subscription = null;
            if (_service != null) _service.Changed -= Render;
            _service = null;
        }
    }
}
