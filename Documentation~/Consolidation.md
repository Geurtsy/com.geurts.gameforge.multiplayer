# Consolidation and adoption

## Source ownership

The sole current package is `com.geurts.gameforge.multiplayer` in `Geurtsy/com.geurts.gameforge.multiplayer`. The Catalogue owns its immutable install target. The former monorepo path and `com.geurts.gameforge.multiplayerprayers` are retired after publication. Source origins and immutable revisions are retained in [provenance](MergeProvenance.md).

General APIs, assembly identities, existing package GUIDs and God settings ownership remain. Cooperative scripts retain their original Unity GUIDs and now live in `Geurts.GameForge.Multiplayer.Cooperative`, split across the existing Multiplayer core and FishNet assemblies. Prayers' separate brick identity and optional Steam integration brick are removed. Cooperative networking now uses Multiplayer's built-in native-session lifetime and general protocol connection.

## Explicit consumer adoption

Publication never changes a live game. Inventory existing source and preserve authored scenes, prefabs, profiles, settings and unrelated edits before a separately confirmed package update. Stop networking, remove the retired Prayers and its optional integration packages through Unity Package Manager, then explicitly adopt the Catalogue's Multiplayer Git target. Do not install both implementations or copy source into a consumer.

Existing general Multiplayer assets keep their references and defaults. The new nested `cooperative` defaults are additive; damaged or unsupported saved data remains a visible failure. The old Prayers settings file is not read, renamed, deleted or automatically converted. Review its values manually into the new owner's Cooperative defaults through the supported UI.

Existing Prayers profiles require assigning the new general protocol reference and matching nonzero session identity in their Inspector, plus code consumers must update assembly/namespace references. Unity script GUID retention does not certify arbitrary serialized managed-reference or custom-adapter migration. Generated assets are create-only; no automatic asset or scene migration is provided. Retain originals until the adopted project is validated.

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
