# Unified release validation

The current [machine-readable evidence](AIUsabilityValidation.json) records exact candidate revisions, dependency inputs, Editor/backend, executed checks and remaining acceptance. Historical records retain their original scope and do not validate this consolidation.

Release validation runs `Tools~/Validate-Release.ps1 -CommandmentsSource <validated-source> -RequireUnityEvidence`, including the shared committed-tree Unity metadata gate. A clean source check alone does not establish compilation or networking behavior.

The merge changes session ownership, admission, spawning and cleanup. Required focused coverage exercises the retained general protocol/recipe, cooperative admission and predicted movement, backend exclusion, explicit leave/rejoin, God disable/re-enable and failure cleanup in a disposable silent Windows fixture. Unity-owned assets and metadata are generated through Unity APIs. No live consumer or user Editor is changed.

Real Steam on distinct accounts/devices, relay/lobby service behavior, native-provider cooperation, customer distribution, IL2CPP and untested targets remain unverified. Local Tugboat or injected native ownership tests do not pass those gates. No visual checks are performed or required.

<!-- GEURTS-RELEASE-CONTEXT:BEGIN -->
```json
{
  "packageId": "com.geurts.gameforge.multiplayer",
  "packageVersion": "0.6.0",
  "dependencies": {
    "com.geurts.gameforge.god": "0.47.0",
    "com.firstgeargames.fishnet": "4.7.2",
    "com.rlabrecque.steamworks.net": "2025.165.0",
    "com.unity.inputsystem": "1.20.0"
  }
}
```
<!-- GEURTS-RELEASE-CONTEXT:END -->
