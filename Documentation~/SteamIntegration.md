# Steam integration — 0.2.0

## Help and dependency profile

Steam P2P uses FishySteamworks through Steamworks.NET and the existing Steam brick's native session. Both transports share Host / Join / Leave and host-authoritative prediction. Actual Steam routing requires deliberately configured separate native testing.

| Dependency | Immutable source | Declared version |
|---|---|---|
| FishNet tag 4.7.3, Assets/FishNet | 73f30cf2425dc808a4f463f0a233d386010810b3 | Package/runtime 4.7.2 |
| FishySteamworks tag 4.1.1, FishNet/Plugins/FishySteamworks | 21e858249249e2c322365fe9fefbe865f290b0d9 | Nested package 4.1.1; root package 4.1.0 |
| Steamworks.NET | c21a8f0e31c56ae8707130967faf491f7dd7c0d8 | 2025.164.1 / SDK 1.64 |
| Optional existing Steam brick | God-neutral platform capabilities | Steam 0.3.0 |

Acquire external sources manually and preserve licences/provenance. This repository redistributes none of them. FishNet remains an unmodified external add-on dependency.

The inspected FishySteamworks folder has no asmdef. The validation layout imports the unmodified transport folder under Assets/Plugins/FishySteamworks, where Assembly-CSharp automatically references FishNet.Runtime and Steamworks.NET. If an enclosing project asmdef exists, explicitly reference those assemblies there. A Git UPM installation of asmdef-free source alone is not the tested compiled transport layout. Do not import its example SteamManager unitypackage. Do not set FISHYSTEAMWORKS, which excludes the inspected implementation.

Tested Steamworks.NET Git package source:

    https://github.com/rlabrecque/Steamworks.NET.git?path=/com.rlabrecque.steamworks.net#c21a8f0e31c56ae8707130967faf491f7dd7c0d8

Install the optional lifetime integration from the same reviewed repository commit:

    https://github.com/Geurtsy/com.geurts.gameforge.multiplayerprayers.git?path=/Integrations~/Steam#<same_reviewed_commit>

This separate God owner depends on both multiplayer and Steam. It closes transport sockets/callbacks before God stops either owner, while the base multiplayer brick still requires only God. Enable it in God before Steam Host/Join. Dependency-order tests cover deliberate stop/restart; the existing Steam 0.3.0 owner's internal callback-pump failure cleanup still needs real-native fault acceptance and native-owner cooperation before release.

## Deliberate native setup

1. Install/configure the optional Steam brick through its supported workflow. It owns the only initialization, callback pump and shutdown. Keep native services off for ordinary local development.
2. Setup > Create Steam P2P assets discovers the installed transport and enables P2P on the inactive prefab. It creates the same example/control assets under the separate Steam folder and initializes no native session.
3. Assign the Steam Session Controls profile in retained bootstrap. Enter the deliberately configured Steam launch context and verify the native owner reports READY and NativeSessionReady.
4. Host on one device and Join its exact SteamID64 from another account/device. The host's local client uses the owner's cached identity. Missing/stopped ownership fails closed. Multiplayer never shuts down another brick's Steam session.

Use distinct accounts on separate devices as [upstream documents](https://github.com/FirstGearGames/FishySteamworks). A single client-host executable is supported; two independent builds with one local Steam account are not a substitute. Steam peer routing does not distribute gameplay authority.

No ticket validation, entitlement policy, private lobby membership, discovery or invite flow is implemented. A compatible connected peer is not proof of game authorization. No AppID file, credentials, store settings or depot uploads are created. AppID 480 remains development-only.

Native host/join, relay behavior, callback cooperation on actual Steam loss, account policy, overlay and customer distribution are separate acceptance gates. Local Tugboat, compiled prefabs and native-off rejection cannot pass them.
