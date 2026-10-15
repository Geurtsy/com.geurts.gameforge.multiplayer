# Latency and bandwidth review

Package version: 0.1.0. First workload: 2–8 player action co-op.

The Commandments multiplayer priority applies to implementation choices. This candidate adds review tools, not a claim of lower measured latency. Defaults are provisional and editable; acceptance thresholds must be agreed against actual gameplay and measured conditions.

## Current review model

| Setting | Initial value | Meaning |
|---|---:|---|
| Simulation | 60 Hz | Planned 16.67 ms tick interval; not applied to FishNet yet. |
| Snapshots | 30 Hz | Planned 33.33 ms send interval, independent of simulation. |
| Interpolation | 1 snapshot | Planned 33.33 ms remote presentation buffer; actual framework smoothing remains unconfigured. |
| p95 application RTT | 100 ms | Provisional review target; not an Internet guarantee or one-way delay. |
| p95 RTT variation | 20 ms | Absolute change between consecutive measured RTTs, not one-way packet jitter. |
| Packet loss | 2% | Provisional test budget; never inferred from RTT samples. |
| Application message | 1000 bytes | Review threshold before headers; not a transport MTU or enforced limit. |
| Total host upload | 512 kbit/s | Decimal kilobits including all actual overhead/retries when measured. |
| Reliable queue age | 50 ms | Review target; no queue monitoring or enforcement is implemented yet. |

At the example estimate of 4000 payload bytes/second per remote client, an eight-player host sends `4000 × 7 × 8 / 1000 = 224 kbit/s` of payload. The hosting client's local path adds no remote upload recipient. This equal-recipient estimate excludes headers, acknowledgements, retransmissions, control traffic and bursts, so it is a lower bound for that workload, not a passing total-bandwidth result. Real interest management can give different recipients different payload rates.

The calculator displays timing components separately. It does not add RTT, scheduling and interpolation into a supposedly exact action latency: input sampling, tick phases, prediction, processing, batching and rendering must be measured at the correct endpoints.

## Adapter requirements

- Keep host/server authority while using supported client prediction/reconciliation for game-owned responsive actions. Apply identical validation to the hosting player's client and remote clients.
- Use observers/interest management and changed-state replication. Quantize only with gameplay-supported precision. Cosmetic state should be derived locally when possible.
- Separate replaceable state and reliable control. Batch within latency budgets, avoid fragmenting hot-path messages, and measure retransmission/head-of-line effects. Bulk transfer must not crowd gameplay queues.
- Measure real message bytes/rates, host upload, queue age, sample age, application RTT distributions, correction/resimulation work, main-thread cost and allocation. Reading no sample must remain Unknown, not zero latency.
- Reuse FishNet timing/transport observations. `LatencyWindow.Record` is O(1), bounded and allocation-free after construction. `Read` sorts fixed reusable scratch space on demand; do not poll it every frame. It is a rolling sample window, not a time window or full-session distribution.
- Record transport overhead and actual unreliable drops independently. Build a game-specific action-to-response measurement; ping alone cannot certify responsiveness.

Inspect Steam batching configuration against the exact transport/SDK. The inspected FishySteamworks candidate sends ordinary reliable/unreliable Steam flags; it does not add NoNagle flags. Do not patch vendor code or force a global zero Nagle delay based on assumption. Measure the exact Steam path and choose a supported integration configuration if transport batching materially affects the agreed budget. [Valve's sockets API](https://partner.steamgames.com/doc/api/ISteamNetworkingSockets) describes send buffering and real-time connection/queue observations.
