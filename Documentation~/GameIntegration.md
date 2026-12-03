# Multiplayer game integration recipe

## Help

Normal Host/Join uses the controller and its Inspector events; no custom adapter is required. For custom game-owned status presentation, borrow the existing God capability using the binding below. Create it after bootstrap, retain it while that view is active, and dispose it when the view closes. Disposing the binding does not stop a session. Disabled/withdrawn Multiplayer reports unavailability and rebinds on re-enable. A constructor callback failure releases its registration before propagating.

## Exact supported code

Import Tools~/Examples/MultiplayerGameRecipe.cs into a game-owned assembly referencing Geurts.GameForge.God and Geurts.GameForge.Multiplayer. No FishNet/Steam SDK types enter this status binding. The disposable fixture names its example assembly Geurts.GameForge.Multiplayer.Recipe.

<!-- GEURTS-EXAMPLE: Tools~/Examples/MultiplayerGameRecipe.cs -->
```csharp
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
```

## Verification

Tests/PlayMode/MultiplayerSessionControllerTests.cs exercises this literal binding with real Tugboat connections, God disable/re-enable, retained settings, cleanup, invalid setup and bulk delivery under packet loss. Run only in the documented disposable marker fixture with -geurts-multiplayer-fixture -disable-audio; unavailable fixture inputs must not count as passes. Tools~/Validation/MultiplayerValidation.cs creates the native fixture assets and build scenes through supported APIs and refuses unmarked/live projects. AIUsabilityValidation.json records the exact executed names, source fingerprint and dependency pins. Runtime/native/device and rendered UI claims remain distinct.

<!-- GEURTS-RELEASE-CONTEXT:BEGIN -->
```json
{
  "packageId": "com.geurts.gameforge.multiplayer",
  "packageVersion": "0.7.0",
  "dependencies": {
    "com.geurts.gameforge.god": "0.47.0",
    "com.firstgeargames.fishnet": "4.7.2",
    "com.rlabrecque.steamworks.net": "2025.165.0",
    "com.unity.inputsystem": "1.20.0"
  }
}
```
<!-- GEURTS-RELEASE-CONTEXT:END -->
