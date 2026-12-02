# Geurts Game Forge Multiplayer

One FishNet client-host brick: general networking and bounded messages, built-in FishySteamworks/Steamworks.NET, plus optional 2–8 player cooperative admission, server spawning, predicted plane movement, runtime controls and actual round-trip/received-segment observations.

God is the sole required Forge brick. The standalone Steam brick is optional; both session workflows acquire or borrow the same supported native-session owner. Ordinary local Tugboat use requires no Steam client or AppID. Real Steam/account/device acceptance remains separate and unverified.

Start at [AI usage](Documentation~/AIUsability.md). Use [general integration](Documentation~/Integration.md) for reusable networking or the [cooperative workflow](Documentation~/Cooperative.md) for the movement example. Both expose the same bounded protocol connection. One backend may be active at a time; setup and module enablement open no connections.

This repository replaces the former monorepo package location and the separate Multiplayer Prayers candidate. Preserve consumer assets and adopt the new Git source explicitly. See [consolidation and adoption](Documentation~/Consolidation.md).

<!-- GEURTS-RELEASE-CONTEXT:BEGIN -->
```json
{
  "packageId": "com.geurts.gameforge.multiplayer",
  "packageVersion": "0.6.4",
  "dependencies": {
    "com.geurts.gameforge.god": "0.47.0",
    "com.firstgeargames.fishnet": "4.7.2",
    "com.rlabrecque.steamworks.net": "2025.165.0",
    "com.unity.inputsystem": "1.20.0"
  }
}
```
<!-- GEURTS-RELEASE-CONTEXT:END -->
