# Validation and delivery

Package version: 0.1.0. Candidate status: unpublished preparation foundation.

## Repeatable checks

`Tools~/Validate-Source.ps1` checks metadata/capability consistency, source boundaries, newline/path policy and required package files. Focused Unity tests in `Tests/Editor` exercise configuration admission, estimates, bounded telemetry, unknown observations, preserved unsupported data, and God-owned disable/restart/withdrawal. Source and test results are separate from native UI/Steam evidence.

Use Git-resolved candidate packages in an isolated short-root Unity fixture. Record the exact candidate commit, dependency graph, licensed local vendor provenance, Editor version and result XML. Test at Unity 6000.6.3f1 and the selected newer 6000.6.5f1. A player build must select Windows x64, backend, stripping and effective scene list deliberately and exercise its actual artifact before any player claim.

## Release gates still required

- New owning remote repository, source publication and a verified immutable versioned release. No new repository URL is fabricated here.
- Native window/embedded Odin appearance and interaction checks at normal/narrow sizes, light/dark skins and normal/high scaling. Background compilation alone cannot pass those checks. Interactive desktop testing was not authorized by this request.
- FishNet/FishySteamworks/Steamworks.NET cohort installation, compilation and actual transport integration.
- Local and multi-device host/client sessions with 2, 4 and 8 total players; late join, disconnect/rejoin, host loss and retained-bootstrap transitions.
- Authority validation for host-local and remote clients; malformed, duplicate, stale and out-of-order requests; bounded queues and retries.
- Repeatable adverse-network runs, then real Steam devices/accounts. Candidate test conditions: 0/50/100/150/250 ms RTT, 0/10/30 ms injected jitter and 0/1/3/5% loss, including asymmetric host upload constraints. These are coverage proposals, not automatic supported limits.
- Measured p50/p95/p99 RTT and game response, sample age, variation, bytes, host upload, message/packet rates, queue age, prediction corrections, CPU and allocation, against a recorded game workload and agreed budget.
- Actual Windows player/backend/stripping coverage before claiming those surfaces; actual native Steam and distribution acceptance remain separate.

Only after the relevant release gates pass may the package enter the authoritative catalogue at its exact published source. The live consuming project adopts published Git sources manually through UPM. Neither an unpublished local commit nor preparation tests establish a networking release.
