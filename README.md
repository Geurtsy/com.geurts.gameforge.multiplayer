# Geurts Game Forge Multiplayer Prayers

**0.2.0 — unreleased integration source candidate.** A separate God-owned brick for 2–8 player client-host co-op using FishNet, local Tugboat and optional FishySteamworks P2P through the existing Steam owner.

Implemented: explicit Host / Join / Leave, bounded compatibility admission, server-owned spawning, a predicted plane-movement example, runtime UI Toolkit controls and actual RTT / received-traffic observations. Startup and Editor setup open no connections. Steam stays native-off until its owner reports READY.

Latency defaults: 60 Hz simulation, 30 Hz authoritative snapshots, two-byte directional input, millimetre XZ positions, unreliable movement, FishNet prediction/reconciliation and bounded input buffering. These are starting points for measurement, not Internet latency guarantees.

Start with [Getting started](Documentation~/GettingStarted.md). Use the brick window's Setup tab to create assets once, place the generated Session Controls prefab in retained SCN_BigBang, then explicitly Host or Join in Play. Existing assets and scenes are preserved.

- [Architecture and API](Documentation~/Architecture.md)
- [Latency and measurement](Documentation~/Latency.md)
- [Steam dependency profile](Documentation~/SteamIntegration.md)
- [Validation and remaining gates](Documentation~/Validation.md)

The package follows the existing bricks' UPM structure, parameterless IBrick discovery, God settings/lifecycle, shared Editor theme, Odin authoring, generated Unity metadata, tests and capabilities. God is the sole required Forge brick; FishNet and Input System are external prerequisites. No vendor source or licensed libraries are redistributed. Collision/combat, lobbies/invites, ticket authentication and host migration are outside this example.
