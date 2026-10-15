# Getting started — 0.2.0

## Help and prerequisites

Use this unreleased source candidate in an isolated project first. Minimum Unity is 6000.6.3f1, Windows x64. Preserve God's supported licensed Odin / Quantum Console installation and the project's dependency graph.

Install God through the existing Forge workflow. Explicitly resolve FishNet in the consumer's Packages/manifest.json using this immutable Git source:

    https://github.com/FirstGearGames/FishNet.git?path=/Assets/FishNet#73f30cf2425dc808a4f463f0a233d386010810b3

The tag is 4.7.3, while that source declares package/runtime 4.7.2. The package prerequisite intentionally says 4.7.2. Pin Multiplayer Prayers to the reviewed source commit from its owning repository. Input System 1.20.0 is required. Steam / FishySteamworks are optional for local Tugboat; see SteamIntegration.md before Steam setup. This guide installs nothing automatically.

## Create and run

1. Enable Multiplayer Prayers in God. Open Tools > Geurts Game Forge > Multiplayer Prayers, or its God brick menu.
2. Review Configuration and save defaults. The next brick start freezes player capacity and simulation/snapshot cadence. Use matching timing on all peers. Saving opens no connection.
3. Setup > Create local Tugboat assets creates new assets under Assets/_Generated/MultiplayerPrayers/Local: inactive network root, predicted pawn with visual smoothing, Input System actions, scene observer, explicit spawnables, profile and Session Controls prefab. Existing folders stop creation. Failed partial assets remain available for inspection.
4. Place UI_Multiplayer_SessionControls.prefab in retained SCN_BigBang and save. Keep one enabled Forge Bootstrap, bootstrap first and content second in the Windows Build Profile. Setup does not edit scenes or the build list.
5. Enter Play from bootstrap and explicitly Host in the runtime panel or Session Controls Inspector. The host contains server plus local client and counts as one player.
6. Run another compatible Windows build. Join localhost on this PC, or the host's LAN address and matching UDP port (default 7770). Move with WASD / left stick. Each owner has a private Input System action clone. View the example through a content-scene camera aimed at the XZ area from -32 to32 metres.
7. Leave removes the client pawn; the host leaving ends everyone's session. Rejoining is explicit. To change transport profiles, leave and wait for stop, then disable/re-enable the brick to release the previous manager.

## Problems and extensions

Read Last Action and Session Result in the controls. Incompatible timing, declared content or example movement rules fail admission. A missing native prerequisite opens no Steam connection. Active/persistent manager prefabs, missing registered pawns and competing managers fail before use. A full session rejects another player.

Startup/admission has a 15-second deadline; authenticated pending admission expires after eight seconds. Tugboat's disconnect timeout is eight seconds. Retry only after the previous transport stops. No automatic retry or migration occurs.

The manager and example party pawns stay in retained bootstrap during ordinary additive content changes. Synchronizing arbitrary game-scene transitions is additional scene-owner integration work; this foundation does not claim readiness across every game transition.

Resolve MultiplayerSessionService through God for Host(profile, port), Join(profile, address, port), Leave(), state, result, authority and observations. MultiplayerSessionControls exposes UnityEvent methods. CoopPredictedPawn.SubmitInput submits owner intent through the same prediction path; ReleaseSubmittedInput restores the authored action. MultiplayerPreparationService remains supported for configuration copies and estimates.

Change Compatibility Id when adding replicated content or game rules. The fingerprint checks declared identity, protocol, timing, speed and bounds; it is not a cryptographic build hash or account authentication. Add actual game permissions, membership, entitlement and combat rules through their owners.
