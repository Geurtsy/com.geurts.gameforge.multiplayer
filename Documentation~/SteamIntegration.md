# Steam integration boundary

Package version: 0.1.0. No native Steam networking is implemented or certified by this preparation candidate.

Selected stack: FishNet client-host, FishySteamworks transport through Steamworks.NET. Local development uses Tugboat and keeps native Steam inactive. The existing Steam brick owns initialization, one main-thread callback pump, platform identity and shutdown. Reuse its successfully owned session; never import the vendor SteamManager example as a second owner.

Inspected external sources:

| Source | Inspected commit | Declared package version | Status |
|---|---|---|---|
| FishNet tag 4.7.3 | `73f30cf2425dc808a4f463f0a233d386010810b3` | 4.7.2 | Source inspected; compatibility unverified. |
| FishySteamworks tag 4.1.1 | `21e858249249e2c322365fe9fefbe865f290b0d9` | 4.1.0 | Source inspected; compatibility unverified. |
| Existing Steam owner's Steamworks.NET profile | `c21a8f0e31c56ae8707130967faf491f7dd7c0d8` | 2025.164.1 / SDK 1.64 | Existing owner's recorded profile; this networking cohort remains unverified. |

Do not convert these observations into a dependency compatibility claim. FishySteamworks' inspected source has no asmdef; confirm its supported import/assembly layout before choosing a separately compiled adapter. Preserve vendor source and licence notices. FishNet is an external dependency/add-on target, not code to copy into a competing networking implementation. No vendor code or licensed libraries are distributed in this candidate.

For explicit Steam testing, require the existing native owner to report real readiness before transport service access. Relay initialization by a transport does not create gameplay authority. Lobby membership, an observed Steam ID or a connected socket is not authorization to mutate game state. Validate session membership, authenticated identities, ownership, payload limits, request rates and current server state.

Transport peer-to-peer routing is compatible with host-server gameplay authority. Host upload and simulation remain limiting resources. Steam relay may improve some routes and is a connectivity/privacy mechanism; it cannot guarantee a particular RTT.

Use separate devices with distinct Steam accounts for real Steam host/client testing, as [FishySteamworks documents](https://github.com/FirstGearGames/FishySteamworks). Two builds on one device with one account do not establish this path. One executable containing the host server and its local client is supported by the selected topology. Tugboat localhost results remain separate evidence.

AppID 480 remains a development sample, never this game's identity. Customer Steam launch/overlay, account admission, relay routes, invites/lobbies, depot delivery and clean-machine acceptance require their actual configured context. This package creates no AppID file, credentials, partner settings, uploads or store configuration.

On failed start, disconnect, module disable, host loss, domain reload and process exit, release owned connections, callback tokens and work. Disabling multiplayer must not shut down a Steam session owned by another brick. Keep the manager in retained SCN_BigBang, and preserve bootstrap during additive content transitions.
