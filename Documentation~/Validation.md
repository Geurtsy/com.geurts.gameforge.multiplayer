# Unified release validation

The current [machine-readable evidence](AIUsabilityValidation.json) records exact candidate revisions, dependency inputs, Editor/backend, executed checks and remaining acceptance. Historical records retain their original scope and do not validate this consolidation.

Release validation runs `Tools~/Validate-Release.ps1 -CommandmentsSource <validated-source> -RequireUnityEvidence`, including the shared committed-tree Unity metadata gate. A clean source check alone does not establish compilation or networking behavior.

Unity 6000.6.10f1 resolves the exact Multiplayer candidate from Git. The focused Editor checks exercise the RTT window, co-op settings and God lifecycle. The Play Mode recipe exercises no-code Host and Join, host loss and restart, invalid configuration and CONTROL delivery during lossy BULK traffic on local Tugboat. The compiler replay restores default diagnostics and treats warnings as errors for the resolved fixture graph.

The [RTT benchmark](Validation/LatencySnapshots.json) compares warm reads against the previous Git release at 256 and 4096 retained samples. It compares an unchanged window and a new sample before each read. These are local CPU and managed allocation observations in the Windows Editor.

The [0.6.0 evidence](AIUsabilityValidation.0.6.0.json) retains eight separate-process co-op scenarios and its Windows x64 Mono build. Those scenarios retain their original source, Editor and dependency profile.

Real Steam on distinct accounts/devices, relay/lobby service behavior, native-provider cooperation, customer distribution, IL2CPP and untested targets remain unverified. Local Tugboat or injected native ownership tests do not pass those gates. No visual checks are performed or required.

<!-- GEURTS-RELEASE-CONTEXT:BEGIN -->
```json
{
  "packageId": "com.geurts.gameforge.multiplayer",
  "packageVersion": "0.6.1",
  "dependencies": {
    "com.geurts.gameforge.god": "0.47.0",
    "com.firstgeargames.fishnet": "4.7.2",
    "com.rlabrecque.steamworks.net": "2025.165.0",
    "com.unity.inputsystem": "1.20.0"
  }
}
```
<!-- GEURTS-RELEASE-CONTEXT:END -->
