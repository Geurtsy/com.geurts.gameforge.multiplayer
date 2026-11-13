// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using Geurts.GameForge.Multiplayer.FishNet;
using System.Globalization;
using FishNet.Object.Prediction;
using FishNet.Transporting;
using FishNet.Utility.Template;
using Geurts.GameForge.God;
using Sirenix.OdinInspector;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Geurts.GameForge.Multiplayer.Cooperative
{
    /// <summary>Small predicted XZ-plane co-op example: clients send two quantized input axes; only the host simulates authoritative bounded positions.</summary>
    /// <remarks>No collision, combat, inventory or game-specific permission model is implied. FishNet supplies ownership, tick ordering, history and reconciliation.</remarks>
    public sealed class CoopPredictedPawn : TickNetworkBehaviour
    {
        /// <summary>Two-byte input payload; FishNet carries the tick and bounded prediction history.</summary>
        public struct MoveData : IReplicateData
        {
            public sbyte Horizontal, Vertical;
            private uint _tick;
            /// <summary>Returns the FishNet input tick.</summary><returns>The assigned tick.</returns>
            public uint GetTick() => _tick;
            /// <summary>Assigns the FishNet input tick.</summary><param name="value">Framework tick.</param>
            public void SetTick(uint value) => _tick = value;
            /// <summary>Releases no resources; the payload contains values only.</summary>
            public void Dispose() { }
        }
        /// <summary>Eight-byte authoritative XZ position in millimetres, with framework-managed reconciliation tick.</summary>
        public struct PositionData : IReconcileData
        {
            public int XMillimetres, ZMillimetres;
            private uint _tick;
            /// <summary>Returns the FishNet state tick.</summary><returns>The assigned tick.</returns>
            public uint GetTick() => _tick;
            /// <summary>Assigns the FishNet state tick.</summary><param name="value">Framework tick.</param>
            public void SetTick(uint value) => _tick = value;
            /// <summary>Releases no resources; the payload contains values only.</summary>
            public void Dispose() { }
        }
        [ForgeSection("Movement example"), BoxGroup("Movement example/Values", false), SerializeField, MinValue(.1f), MaxValue(20), Tooltip("Authoritative plane speed in metres per second. Host and remote inputs use the same clamping path.")]
        private float _speed = 6;
        [ForgeSection("Movement example"), BoxGroup("Movement example/Values", false), SerializeField, MinValue(1), MaxValue(100), Tooltip("Symmetric XZ arena bounds in metres. This example has no collision or game-specific movement rules.")]
        private float _halfExtent = 32;
        [ForgeSection("Movement example"), BoxGroup("Movement example/Values", false), SerializeField, Tooltip("Vector2 Input System action enabled only for the owner using a private action clone. Setup supplies keyboard and gamepad bindings.")]
        private InputActionReference _moveAction = null;
        private InputAction _ownedAction;
        private Vector2 _submittedInput;
        private bool _hasSubmittedInput;
        private uint _lastServerTick = uint.MaxValue;
        private int _snapshotDivisor = 2;
        public ulong SimulatedSteps { get; private set; }
        public ulong Reconciliations { get; private set; }
        public float MaximumCorrectionMetres { get; private set; }
        public string RuleSignature => _speed.ToString("R", CultureInfo.InvariantCulture) + ":" + _halfExtent.ToString("R", CultureInfo.InvariantCulture);

        /// <summary>Validates the finite movement limits shared by local and remote execution.</summary>
        /// <returns>An issue or an empty string.</returns>
        public string ValidatePawn() => !float.IsNaN(_speed) && !float.IsInfinity(_speed) && _speed >= .1f && _speed <= 20 &&
            !float.IsNaN(_halfExtent) && !float.IsInfinity(_halfExtent) && _halfExtent >= 1 && _halfExtent <= 100 ? "" : "Speed must be 0.1–20 and half extent 1–100, both finite.";

        /// <summary>Captures the owning session's frozen snapshot cadence.</summary>
        public override void OnStartNetwork()
        {
            base.OnStartNetwork();
            // FishNet instantiates remote runtime prefabs into the client's active content scene.
            // Retain the entire party on both peers, so ordinary additive content unload cannot destroy replication state.
            if (gameObject.scene != NetworkManager.gameObject.scene)
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(gameObject, NetworkManager.gameObject.scene);
            var driver = NetworkManager.GetComponent<MultiplayerNetworkDriver>();
            _snapshotDivisor = driver.Configuration.simulationTickRate / driver.Configuration.snapshotRate;
            _lastServerTick = uint.MaxValue;
        }
        /// <summary>Creates an independent input action for this client's owned pawn.</summary>
        public override void OnStartClient()
        {
            base.OnStartClient();
            if (IsOwner && _moveAction && _moveAction.action != null) { _ownedAction = _moveAction.action.Clone(); _ownedAction.Enable(); }
        }
        /// <summary>Releases the private input action when despawned or disconnected.</summary>
        public override void OnStopClient()
        { _ownedAction?.Dispose(); _ownedAction = null; _hasSubmittedInput = false; base.OnStopClient(); }

        /// <summary>Submits a local owner's intent for UI or deterministic automation; it still passes through FishNet prediction and host validation.</summary>
        /// <param name="input">Direction intent. Invalid values become zero and magnitude is capped at one.</param>
        /// <returns>Whether this instance owns the pawn and accepted the intent.</returns>
        public bool SubmitInput(Vector2 input)
        { if (!IsOwner) return false; _submittedInput = Sanitize(input); _hasSubmittedInput = true; return true; }
        /// <summary>Returns control to the authored Input System action.</summary>
        public void ReleaseSubmittedInput() { _hasSubmittedInput = false; _submittedInput = Vector2.zero; }
        /// <summary>Rejects non-finite intent and caps diagonal speed before quantization.</summary>
        /// <param name="input">Untrusted local or decoded intent.</param><returns>A finite direction of at most unit magnitude.</returns>
        public static Vector2 Sanitize(Vector2 input) => float.IsNaN(input.x) || float.IsInfinity(input.x) || float.IsNaN(input.y) || float.IsInfinity(input.y)
            ? Vector2.zero : Vector2.ClampMagnitude(input, 1);
        /// <summary>Decodes the complete two-byte input domain, rejecting reserved -128 values and capping diagonals on the host too.</summary>
        /// <param name="horizontal">Quantized X intent.</param><param name="vertical">Quantized Z intent.</param><returns>Validated movement intent.</returns>
        public static Vector2 Decode(sbyte horizontal, sbyte vertical) => horizontal == sbyte.MinValue || vertical == sbyte.MinValue ? Vector2.zero : Sanitize(new Vector2(horizontal / 127f, vertical / 127f));

        /// <summary>Samples owner intent once per simulation tick and submits it through FishNet prediction.</summary>
        protected override void TimeManager_OnTick()
        {
            MoveData data = default;
            if (IsOwner)
            {
                Vector2 input = _hasSubmittedInput ? _submittedInput : _ownedAction?.ReadValue<Vector2>() ?? Vector2.zero;
                input = Sanitize(input); data.Horizontal = (sbyte)Mathf.RoundToInt(input.x * 127); data.Vertical = (sbyte)Mathf.RoundToInt(input.y * 127);
            }
            Move(data);
        }
        /// <summary>Produces the authoritative recovery state after each simulation tick.</summary>
        protected override void TimeManager_OnPostTick() => CreateReconcile();
        /// <summary>Sends authoritative state at the configured snapshot rate and keeps client local recovery states each tick.</summary>
        public override void CreateReconcile()
        {
            if (IsServerInitialized && TimeManager.LocalTick % _snapshotDivisor != 0) return;
            Vector3 position = transform.position;
            ReconcilePosition(new PositionData { XMillimetres = Mathf.RoundToInt(position.x * 1000), ZMillimetres = Mathf.RoundToInt(position.z * 1000) });
        }
        /// <summary>Applies bounded intent with at most one authoritative movement step per host tick.</summary>
        [Replicate]
        private void Move(MoveData data, ReplicateState state = ReplicateState.Invalid, Channel channel = Channel.Unreliable)
        {
            // A backlog or repeated input may never buy more than one authoritative movement step per server tick.
            if (IsServerInitialized) { uint tick = TimeManager.LocalTick; if (_lastServerTick == tick) return; _lastServerTick = tick; }
            Vector2 direction = Decode(data.Horizontal, data.Vertical);
            Vector3 position = transform.position + new Vector3(direction.x, 0, direction.y) * (_speed * (float)TimeManager.TickDelta);
            position.x = Mathf.Clamp(position.x, -_halfExtent, _halfExtent); position.z = Mathf.Clamp(position.z, -_halfExtent, _halfExtent);
            transform.position = position; SimulatedSteps++;
        }
        /// <summary>Restores the host's quantized position before FishNet replays prediction history.</summary>
        [Reconcile]
        private void ReconcilePosition(PositionData data, Channel channel = Channel.Unreliable)
        {
            Vector3 position = new Vector3(data.XMillimetres * .001f, transform.position.y, data.ZMillimetres * .001f);
            MaximumCorrectionMetres = Mathf.Max(MaximumCorrectionMetres, Vector3.Distance(position, transform.position));
            transform.position = position; Reconciliations++;
        }
    }
}
