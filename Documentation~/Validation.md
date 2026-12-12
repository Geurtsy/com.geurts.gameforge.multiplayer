# Unified release validation

The current [machine-readable evidence](AIUsabilityValidation.json) records exact candidate revisions, dependency inputs, Editor/backend, executed checks and remaining acceptance. Historical records retain their recorded sources and coverage.

The hosted release workflow runs `Tools~/Validate-Release.ps1 -CommandmentsSource <validated-source> -RequireUnityEvidence` against a pinned Commandments revision. It checks the committed Unity metadata, the Multiplayer dependency declaration and the exact-source Unity evidence.

Unity 6000.6.10f1 resolves the exact Multiplayer candidate from Git. The Editor tests verify that clean shutdown releases the attempt marker and failed native startup or shutdown retains it. The Play Mode recipe exercises no-code Host and Join, host loss and restart, invalid configuration and CONTROL delivery during lossy BULK traffic on local Tugboat. The compiler replay restores default diagnostics and treats warnings as errors. In a separate Windows Unity Editor, the real Steam client created a private lobby on App ID 480 in two consecutive Play Mode runs with a domain reload and clean shutdown between them.

The [0.7.0 RTT evidence](AIUsabilityValidation.0.7.0.json) retains the prior average and percentile checks.

The [0.6.5 reassembly measurement](AIUsabilityValidation.0.6.5.json) records matched receive-path timings with zero and eight incomplete messages. Expiry tests preserve the original deadline when a fragment is repeated, and the Tugboat recipe verifies CONTROL delivery during lossy BULK transfer.

The [Editor admission observation](Validation/EditorAdmission063.json) records the current timed refresh, owner-stop and rebuild checks, fresh save refusal after guidance drift and the warmed allocation comparison.

The historical [calibrated RTT report](Validation/RttQualification062.json) compares warmed fresh-sample reads in 0.6.1 and 0.6.2 at 256 and 4096 retained samples. For allocation counts it uses Unity's GC.Alloc marker, with a positive control before the measured reads. Across 128 repeated reads, 0.6.0 recorded 256 events and 0.6.1 and 0.6.2 each recorded zero. The managed bytes counter in the [0.6.1 report](AIUsabilityValidation.0.6.1.json) missed the baseline allocations. The calibrated counts describe the recorded Windows Editor workload.

The [0.6.0 evidence](AIUsabilityValidation.0.6.0.json) retains eight separate-process co-op scenarios and its Windows x64 Mono build. Those scenarios retain their original source, Editor and dependency profile.

The real Steam smoke used one account. Joining from a second account or device, Steam relay and overlay behavior, native-provider cooperation, customer distribution, IL2CPP and other targets remain unverified.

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
