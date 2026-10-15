# Latency — 0.2.0

Responsiveness is the highest multiplayer priority. The defaults separate 60 Hz simulation (16.67 ms) from 30 Hz authoritative snapshots (33.33 ms). An owner predicts on the next input tick and reconciles through FishNet instead of waiting for a round trip.

Movement uses unreliable delivery to avoid old motion accumulating behind reliable retries. Two quantized signed bytes carry input; two millimetre integers carry authoritative plane position. Framework ticks, identifiers, batching, redundant history and transport overhead add to these payloads. Admission is finite and reliable. The three-input server queue drops excessive input, and a simulation guard prevents extra authoritative movement steps per tick. There is no custom unbounded input/retry queue.

Visual smoothing defaults to one owner tick and two spectator ticks. Setup bakes requested snapshot interpolation into generated assets with a one-tick minimum; saving defaults preserves existing prefabs. This is presentation delay, not measured network latency.

Default p95 RTT 100 ms, RTT variation 20 ms, loss 2%, total host upload 512 kbit/s, message review threshold 1000 bytes and reliable queue age 50 ms remain provisional review budgets. These values are neither universal acceptance limits nor transport enforcement. Equal-recipient budget estimates are not measured upload.

The service uses actual FishNet RTT updates, including framework scheduling/smoothing. LatencyWindow computes nearest-rank p95 and chronological absolute RTT variation using reusable storage; recording allocates nothing. Empty observations are unknown, never zero. Samples reset when sessions change/fail. No extra ping stream is added.

Received-byte counters exclude transport framing/retries. Measure actual host egress separately before release. Do not infer packet loss or queue age from RTT. FishySteamworks send flags remain unchanged; no unmeasured NoNagle benefit is claimed.

Measure two-player and eight-player workloads, owner response, reconciliations and settled authority under baseline and varying delay/loss/reordering. Exercise late join, capacity/profile rejection, leave/rejoin and host loss. Include host simulation/rendering cost. Loopback and injected conditions do not establish real-device Steam or Internet performance.
