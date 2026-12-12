# Multiplayer integration

## Help: no-code setup

1. Prepare the catalogue's God and Compatibility releases and licensed libraries. In God, select Multiplayer's Install: review the latest stable official FishNet and Steamworks.NET versions and exact commits together with the brick. FishySteamworks is included once and checked against its latest stable upstream release. Unity installs the confirmed group in one transaction before importing scripts. Cancel or failed resolution starts no package request. Preserve existing imports; manual/duplicate imports require reconciliation rather than overwrite.
2. Open **Tools > Geurts Game Forge > Multiplayer**. Create new inactive network templates with canonical DATA/CTRL names, create a protocol definition, and assign both object references.
3. Open the existing retained **SCN_BigBang** scene additively. Use **Add session controller to loaded bootstrap**. The action records Undo, refuses an existing controller, and leaves saving the scene explicit. Required first scenes remain SCN_BigBang then SCN_DevPlayground.
4. Review and save God-managed defaults. Local mode uses Tugboat and no native Steam. The default bind address is 127.0.0.1; select 0.0.0.0 or the intended interface explicitly for LAN hosting. Ports and addresses are external network identities, not asset lookup keys.
5. Enter Play. On the controller use **Host**, including its local authenticated client. Another process uses **Join** with the same nonzero session identity, protocol and host address. Wire Connected/Disconnected/Failed UnityEvents to presentation. **Stop** preserves references/defaults. Disabling Multiplayer through God also stops this owner and releases sockets.

Set templates/protocol by object pickers or drag-and-drop. The legacy configurationResource setting remains for existing Resources-based code integrations; normal controller wiring is reference-based. Runtime-created managers retain ordinary bootstrap ownership, with FishNet automatic persistence disabled before Awake. No DontDestroyOnLoad or content-scene takeover is introduced.

For included compatibility admission, server spawning and predicted movement, select the [cooperative workflow](Cooperative.md). It uses this same runtime, native ownership and bounded message connection; general game-policy extensions below remain supported.

## Runtime and protocol

MultiplayerSessionController.Configure supplies typed templates/protocol, session identity, address and capacity (2–64). Host/Join/Stop share the Editor configuration and lifecycle rules. Snapshot and Changed expose real safe state; StatusMessage and ObserverFailure remain readable without Diagnostics. Duplicate starts preserve the existing manager. Failure never selects another transport. Connection and Manager expose supported extensions, not permission to bypass the game's authority.

MultiplayerProtocolDefinition.CreateContract captures unique operation numbers, lanes, payload bounds and sender direction. Connections retain an immutable captured table. Games can instead supply MultiplayerProtocolContract directly to MultiplayerSessionRuntime.CreateConnection. Custom message serialization, admission, authoritative spawning and permissions are documented code-required game-policy extensions; ordinary host/join remains no-code. Use FishNet's supported scene objects/RPC/prediction/observer facilities where appropriate rather than inventing game state in this brick.

The existing reusable runtime owns one configured manager and all registered game adapters, callbacks and native leases. Dispose it on leave/disable. CONTROL is reliable; REALTIME is replaceable; BULK has bounded selective fragment repair, retained budgets and deadlines. Acknowledgements reduce the remaining fragment count once per fragment. Frames use the established GGF2/version1 format, 24-byte header, 960-byte fragment cap and 65535-byte logical cap. Protocol validation does not authenticate arbitrary gameplay requests. No bandwidth-saving delay is added to control. Measure latency first, then bandwidth.

## Native Steam and ownership

Steam mode is part of this same kit and requires an explicit matching AppID/client/account context. Multiplayer borrows God's matching registered native owner or reserves and initializes its own source when the optional Steam brick is absent. Both providers share one initializer, frame pump and shutdown owner. Register dependents with the lease and stop them before shutdown; borrower release does not shut down another owner. On Windows, a clean shutdown of a Multiplayer-owned Steam session releases its Editor process marker. Stop Play Mode, then enter it again to create a fresh session in the same Editor. A failed initialization or shutdown keeps the marker and requires a fresh Editor process. If the Steam brick owns the session, its lifecycle and restart policy still apply. Native implementation and managed ownership checks do not establish actual Steam P2P/account/overlay behavior.

Use distinct accounts/devices when performing real FishySteamworks validation. This is recommended test setup, not a required condition to publish or catalogue the brick. Record unperformed native cases as unverified, never passed. Direct Host/Join takes the host endpoint; the existing MultiplayerSteamLobbies APIs remain separate explicit extensions for discovery/invites. Host migration, automatic replacement-session reconnect and dedicated-server deployment are not promised.

## Dependencies and provenance

God minimum 0.47.0 supplies the shared lifecycle, native-session contracts and canonical authoring/theme API. The optional standalone Steam brick is not a package dependency. FishNet and Steamworks.NET are external prerequisites declared semantically; immutable Git sources belong only in a consuming manifest. FishySteamworks 4.1.1 vendor C# source matches upstream commit 21e858249249e2c322365fe9fefbe865f290b0d9 unchanged, with its BSD notice and assembly wrapper. MultiplayerDependencies.json declares this included identity for God to verify against the latest stable release. Its package version must match the selected release before God resolves any dependency jobs. New upstream releases remain unqualified until a newer Multiplayer release verifies them; the installer reports the difference and retains its newest verified compatible transport without a duplicate external import.

Installation resolves the newest verified compatible stable official FishNet/Steamworks.NET releases at the current explicit action; package.json holds semantic minimums. Existing current/newer packages remain installed, and a stale review, failed/offline source or unsupported local replacement blocks dispatch. Manual UPM installation outside God requires preparing those external packages explicitly. Installation does not certify arbitrary new upstream compatibility; actual compiler/runtime qualification is recorded separately below.

Historical 0.4.0 validation used the qualified private external profile FishNet 5.0.4-geurts.1 at ac6f02852fd01ca777e605372c501ae859318019, descended from official tag 4.7.3 (73f30cf2425dc808a4f463f0a233d386010810b3). It retains the reviewed compatibility repairs, restores two exact original vendor binary assets from their LFS pointer hashes and includes the existing Editor upgrade tools in the UPM assembly graph. It is not an official FishNet release or a public install source. Acquire licensed vendor inputs separately and use the recorded maintained profile or independently qualify a different complete profile; do not claim arbitrary upstream versions are warning-free. Steamworks.NET 2025.164.2-geurts.1 at 236dc2e20b1f89fc31f298e4156044f7aae357d4 is the reviewed maintained wrapper input. The owning validation record lists all other immutable dependencies. No external dependency source, paid library or compiled library is redistributed in this brick.

Owner release validation requires `Tools~/Validate-Release.ps1 -CommandmentsSource <selected-validated-source> -RequireUnityEvidence`. It invokes the shared committed-tree Unity metadata gate, checks the literal example and compares source fingerprints. The selected source must include Tools/ValidateGeurtsBrickSources.ps1. A declaration, successful install or local transport result never certifies native Steam.
Current qualification uses official FishNet tag 4.7.3 (UPM manifest 4.7.2) and Steamworks.NET 2025.165.0, prepared by Compatibility 0.4.0 as 4.7.3-geurts.1 and 2025.165.1-geurts.1. FishNet 4.7.4 was tested and rejected for missing Yak methods. The complete 84-assembly graph has zero default-policy compiler diagnostics; 18 focused Unity cases and native/host parity for all 2300 dependency members pass. Other source versions/custom forks remain unqualified. The earlier Dreadvault label records historical dependency provenance, not a game dependency. No private vendor source is uploaded.

## Preservation and limits

CreateCanonicalAt is the preferred new asset-authoring API; CreateAt retains its established legacy generated filenames for existing callers. Existing GUIDs and assets are not renamed or converted. Settings are owned by com.geurts.gameforge.multiplayer only; malformed/stale writes fail without replacing saved data. Editor methods do not save unrelated scenes or start services. Package/source publication does not install into any live game.

<!-- GEURTS-RELEASE-CONTEXT:BEGIN -->
```json
{
  "packageId": "com.geurts.gameforge.multiplayer",
  "packageVersion": "0.7.2",
  "dependencies": {
    "com.geurts.gameforge.god": "0.47.0",
    "com.firstgeargames.fishnet": "4.7.2",
    "com.rlabrecque.steamworks.net": "2025.165.0",
    "com.unity.inputsystem": "1.20.0"
  }
}
```
<!-- GEURTS-RELEASE-CONTEXT:END -->
