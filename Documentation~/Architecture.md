# Architecture — 0.2.0

## Help and lifecycle

MultiplayerPrayersBrick follows IBrick discovery, God settings validation, context-provided capabilities and idempotent stop. It publishes MultiplayerPreparationService, MultiplayerSessionService and neutral IForgeNetworkContext. Starting the brick creates no object, socket or native session.

Explicit Host / Join validates an authored inactive root before FishNet Awake. Persistence and automatic headless hosting must already be off. One selected transport and an explicit predicted pawn collection are required. The clone moves to ordinary retained bootstrap before activation. God stop releases connections, events, broadcasts, diagnostics registration and the root. No first-party DontDestroyOnLoad path is used.

God has no FishNet or Steam SDK dependency. This package references external FishNet. Steam profile setup discovers the installed FishySteamworks component through TypeCache and serializes it on the prefab, without a core compile dependency on Steam. Native initialization, callbacks and shutdown remain with the existing Steam owner.

## Admission and authority

Host starts a server, then its local client after server Started. Every client passes the same authenticated FishNet connection path and fixed-size hello. The server checks protocol/fingerprint and initial scene readiness before spawning one owned pawn and sending a reliable welcome. Repeated or incompatible hello messages disconnect. Capacity includes the host and is limited to 2–8.

At most that many authenticated pending records are retained, with eight-second expiration; startup times out at 15 seconds. Generated prediction settings drop excess input with a three-input server queue. The example additionally permits at most one authoritative movement step per server tick. Local host input uses the same clamp/step path.

IDLE -> STARTING_HOST/JOINING -> HOSTING/CONNECTED -> LEAVING -> IDLE is the normal flow. Failure stops the transport and retains a reason; retry is explicit after stop. Stale welcome messages cannot reactivate a leaving session. Host loss ends the session; migration is unsupported.

FishNet connection authentication and compatibility do not implement Steam tickets, entitlement, private lobby membership or game permissions. The compatibility hash detects declared drift; it is not an authentication credential.

## Replication

Owners submit two signed-byte direction axes through supported FishNet prediction. FishNet provides ownership checks, tick ordering, redundant history and reconciliation. The host rejects reserved -128 input, caps diagonal magnitude, applies authored speed/bounds and accepts no client position.

The example simulates an XZ plane at 60 Hz and sends eight-byte millimetre XZ authoritative state at 30 Hz. Clients create local recovery state each tick. Movement/reconcile delivery is unreliable; admission is reliable. State forwarding makes the small party relevant to one another. SceneCondition restricts visibility to the ready retained party scene. Larger worlds need game-specific interest management.

The visual child smooths the owner by one tick and spectators by two default ticks. Setup bakes requested snapshot interpolation into the prefab with a minimum of one FishNet tick. Saving defaults never silently rewrites existing prefab smoothing. There is no duplicate NetworkTransform stream, Rigidbody, collision, combat or inventory simulation.

## Observations

Latency retains 256 actual FishNet RTT samples. Consecutive absolute RTT variation is not one-way jitter. Incoming byte/packet counters measure transport-delivered FishNet segments, excluding IP/UDP/Steam headers and retransmissions. Summed remote receive rates are a limited delivered host fan-out observation, not wire upload. Packet loss and reliable queue age remain unknown. Diagnostics receives read-only connection/authority facts while the manager is owned.
