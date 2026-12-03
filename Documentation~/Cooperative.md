# Cooperative workflow

## Help: no-code setup

1. Install the current Catalogue Multiplayer source and its reviewed external dependencies through God. Licensed Odin Inspector/Quantum Console remain private prerequisites. The package includes FishySteamworks; do not import a duplicate transport or SteamManager.
2. Enable Input System in Unity's Player settings for keyboard/gamepad actions, then open Tools > Geurts Game Forge > Multiplayer. Review the Cooperative defaults: 2–8 total players, 60 Hz simulation, 30 Hz authoritative snapshots and review-only budgets. Save explicitly. Generic sessions retain their independent 2–64 capacity. The Cooperative budget review section calculates timing and payload-only host fan-out from the current draft without connecting. Reload saved defaults preserves storage and discards the draft only after explicit confirmation.
3. Choose Create local cooperative assets or Create Steam cooperative assets. These create only a new `Assets/_Generated/Multiplayer/Cooperative/Local` or `Steam` folder. Existing folders cause a visible refusal. The saved profile contains typed inactive-manager, pawn and general-protocol references.
4. Place the generated `UI_Multiplayer_SessionControls.prefab` in the ordinary retained SCN_BigBang scene. Preserve existing content and use one session controller workflow at a time. Select matching local/Steam God defaults; native Steam remains off for local development.
5. Enter Play. Host starts an authoritative server and its real local client. Another Windows process uses Join with the host address, same profile/protocol/session identity and control port. WASD or the gamepad left stick submits owner intent. Leave releases the shared runtime. God disable also stops the backend. Entering Play, enabling controls and opening the Editor view do not connect automatically.

Setup creates a predicted NetworkObject, an explicit spawnable collection, Input System action references, scene relevance and the runtime UI Toolkit controls. Prefab interpolation is baked during creation; saving defaults never rewrites existing assets. Missing or incompatible references fail before activation.

## Supported APIs and ownership

Assembly `Geurts.GameForge.Multiplayer.FishNet`, namespace `Geurts.GameForge.Multiplayer.Cooperative`, owns `MultiplayerSessionControls`, `MultiplayerSessionService`, `MultiplayerNetworkProfile` and `CoopPredictedPawn`. Resolve `Session` through the existing controls after an explicit Host/Join. Advanced callers may construct one passive `MultiplayerSessionService` with a copy of `IGameForgeMultiplayerService.Configuration`; Host/Join still require the running God capability and sole backend lease. Dispose caller-owned services. Do not create another manager.

`Session.Connection` is the same `MultiplayerConnection` used by the general workflow. Its CONTROL/REALTIME/BULK lanes retain bounds, selective bulk repair and protocol validation. Cooperative application sends/receives require that exact peer to complete admission. Define project-specific operations and handle messages through supported adapters; game authorization and serialization remain code-required extensions. The generated profile supplies a valid editable starting table.

The host checks a fixed-size compatibility greeting and actual scene readiness before spawning one owned pawn. The fingerprint covers declared compatibility, tick/snapshot cadence, movement rules, wire session identity and the operation table. It detects drift; it is not an authentication credential. Pending admission is bounded and times out after eight seconds; connection startup times out after fifteen seconds. Host and remote inputs use the same validation path.

The movement example sends two signed-byte axes and reconciles millimetre XZ positions using FishNet prediction. Inputs are finite, diagonal magnitude is capped, bounds/speed are host-controlled, and only one authoritative movement step per server tick is allowed. No collider, combat or inventory simulation is supplied. Extend game-specific movement deliberately rather than treating this example as a full character controller.

God provides `MultiplayerPreparationService` from assembly `Geurts.GameForge.Multiplayer`, in the same Cooperative namespace. `CopyConfiguration` and `Review` expose frozen defaults and timing/payload estimates without creating a session. They invalidate on module disable. All persisted defaults belong to `com.geurts.gameforge.multiplayer`.

## Measurements and failure checks

`Session.Latency` retains 256 actual FishNet RTT samples and consecutive RTT variation. Reads reuse the latest statistics until a new sample arrives or the session clears its observations. Received byte/packet counters cover delivered FishNet segments, excluding native headers and retransmissions. They are not wire upload, packet loss or one-way jitter measurements. Provisional budgets are estimates, not guarantees. Host loss ends the session visibly; reconnect is explicit and host migration is unsupported.

Verify that Host includes its local pawn, Join receives authoritative state, owner input predicts locally, invalid profiles are rejected and Leave/God disable release the backend, manager and diagnostics provider. Current executed checks and remaining limits are recorded in [validation](Validation.md). Local results do not establish native Steam routing, account policy, relay or customer distribution acceptance.

## Reading RTT

Use `LatencyWindow.ReadAverageMilliseconds()` when a consumer needs only the mean of retained RTT samples. It returns NaN until a sample has arrived and reuses a computed mean until a new sample or a session reset. Cooperative Diagnostics ping uses this path. Use `LatencyWindow.Read()` for the full count, mean, p95 RTT and p95 consecutive variation.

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
