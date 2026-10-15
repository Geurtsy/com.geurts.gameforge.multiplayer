# GeurtsGameForgeMultiplayerPrayers

Version **0.1.0 preparation candidate** for **2–8 player action co-op**. Development source is hosted in [the owning repository](https://github.com/Geurtsy/com.geurts.gameforge.multiplayerprayers); a versioned package release and catalogue admission remain pending.

This brick follows the existing Forge package layout and God's lifecycle/settings ownership. It implements a no-code configuration draft, explicit saves, a timing/upload budget calculator and a bounded RTT statistics utility. It does **not** implement hosting, joining, matchmaking, player replication, prediction, scene synchronization or a native Steam session.

## Help

Use **Tools > Geurts Game Forge > Multiplayer Prayers**, or the installed brick menu inside God. Edit **Configuration**, save preparation defaults, and inspect **Budget review**. Each tab has labelled collapsible sections; Help is available locally in the window.

The initial profile uses 60 simulation ticks/second, 30 planned snapshots/second and one planned interpolation snapshot. These are editable starting values for measurement. They neither change FishNet configuration nor establish an accepted performance target. The window shows estimates separately from actual observations.

Required for the preparation package: Unity 6000.6.3f1 or newer, God at its declared minimum, and the separately licensed Odin Inspector and Quantum Console prerequisites. Install released Forge packages from the authoritative catalogue. This source candidate is for development and isolated Git-resolved validation; it is not a released catalogue package or an instruction to install it in a live project.

The selected implementation direction is **FishNet + client-host**, **Tugboat for local tests**, and **FishySteamworks through Steamworks.NET for Steam**. Follow the [current multiplayer policy](https://github.com/Geurtsy/GeurtsGameForge_Commandments/blob/2d7e3ff8038da1398532786f0f53206b1345d5c1/GeurtsTechniques/GeurtsMultiplayerTechnique.md).

Preparation validation: 16 focused tests passed on each of Unity 6000.6.3f1 and 6000.6.5f1; the minimum Editor's Windows x64 Mono High-stripped player passed six preparation checks. Native Editor acceptance, actual networking/latency and Steam remain unverified. See the scoped [validation record](Documentation~/Validation.md).

- [Getting started and settings](Documentation~/GettingStarted.md)
- [Package architecture and source review](Documentation~/Architecture.md)
- [Latency and bandwidth review](Documentation~/Latency.md)
- [Steam integration boundary](Documentation~/SteamIntegration.md)
- [Validation and remaining release gates](Documentation~/Validation.md)
- [Machine-readable capabilities](ForgeCapabilities.json)

Implementation-specific guides belong here; authoritative generic standards remain in Commandments. This package adds no automatic package acquisition, updates, native activation or project-scene changes.
