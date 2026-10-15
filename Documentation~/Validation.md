# Validation and delivery

Package version: 0.1.0. Candidate status: preparation development source; versioned release and consumer adoption remain pending.

Owning repository: [Geurtsy/com.geurts.gameforge.multiplayerprayers](https://github.com/Geurtsy/com.geurts.gameforge.multiplayerprayers). Publication of development source does not pass the native, networking or versioned-release gates below.

## Repeatable checks

`Tools~/Validate-Source.ps1` checks metadata/capability consistency, source boundaries, newline/path policy and required package files. Focused Unity tests in `Tests/Editor` exercise configuration admission, estimates, bounded telemetry, unknown observations, preserved unsupported data, and God-owned disable/restart/withdrawal. Source and test results are separate from native UI/Steam evidence.

`Tools~/New-ValidationFixture.ps1` creates a new isolated Git-resolved fixture using existing licensed local vendor inputs without redistribution. `Tools~/Run-EditorTests.ps1` waits for process completion, verifies the Git-resolved source and rejects missing XML, zero executed tests, failure outcomes and nonzero exits.

## Recorded candidate results — 15 October 2026

The imported runtime, Editor and test source at candidate `67ecfcce0df2138a2f4f6c8fa56395df69162b19` passed **16 tests on Unity 6000.6.3f1** and **16 tests on Unity 6000.6.5f1**, with zero failures or skips. This includes a 10,000-record RTT sampling test reporting zero allocated bytes during recording after construction. A Windows x64 **Mono, High stripping** preparation build on 6000.6.3f1 passed **six actual player checks** with exit code zero. These results cover preparation only; they establish no transport, Steam or gameplay responsiveness result.

The Windows build reports zero errors and twelve warnings from the existing Quantum Console payload. Vendor source is preserved; all 327 copied non-metadata vendor files match their private fixture inputs. No newly introduced package compiler warning was observed. The first zero-case run is preserved as a failed validation attempt: missing Unity import metadata caused the original candidate files to be ignored. Unity generated the corrected metadata through inert isolated imports, and the successful runs compiled and executed the actual new assemblies.

Detailed source fingerprints and result locations are in `ValidationResults.json`. Later package-only guides/tooling/metadata summaries do not renew unperformed behavior; source equivalence is checked against the tested candidate. Native no-code controls, native appearance, IL2CPP, real multiplayer and Steam remain unverified.

Use Git-resolved candidate packages in an isolated short-root Unity fixture. Record the exact candidate commit, dependency graph, licensed local vendor provenance, Editor version and result XML. Test at Unity 6000.6.3f1 and the selected newer 6000.6.5f1. A player build must select Windows x64, backend, stripping and effective scene list deliberately and exercise its actual artifact before any player claim.

## Release gates still required

- A verified immutable versioned package release after the applicable acceptance gates. Remote development source is not a released catalogue package.
- Native window/embedded Odin appearance and interaction checks at normal/narrow sizes, light/dark skins and normal/high scaling. Background compilation alone cannot pass those checks. Interactive desktop testing was not authorized by this request.
- FishNet/FishySteamworks/Steamworks.NET cohort installation, compilation and actual transport integration.
- Local and multi-device host/client sessions with 2, 4 and 8 total players; late join, disconnect/rejoin, host loss and retained-bootstrap transitions.
- Authority validation for host-local and remote clients; malformed, duplicate, stale and out-of-order requests; bounded queues and retries.
- Repeatable adverse-network runs, then real Steam devices/accounts. Candidate test conditions: 0/50/100/150/250 ms RTT, 0/10/30 ms injected jitter and 0/1/3/5% loss, including asymmetric host upload constraints. These are coverage proposals, not automatic supported limits.
- Measured p50/p95/p99 RTT and game response, sample age, variation, bytes, host upload, message/packet rates, queue age, prediction corrections, CPU and allocation, against a recorded game workload and agreed budget.
- Actual Windows player/backend/stripping coverage before claiming those surfaces; actual native Steam and distribution acceptance remain separate.

Only after the relevant release gates pass may the package enter the authoritative catalogue at its exact published source. The live consuming project adopts published Git sources manually through UPM. Neither an unpublished local commit nor preparation tests establish a networking release.
