// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using FishNet.Broadcast;
using FishNet.Connection;
using FishNet.Managing;
using FishNet.Transporting;
using Geurts.GameForge.God;
using Geurts.GameForge.Multiplayer.Cooperative;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Geurts.GameForge.Multiplayer.Cooperative.Validation
{
    /// <summary>Private multi-process Windows acceptance driver. This file is excluded from the distributed runtime assembly.</summary>
    public sealed class PlayerCoopProbe : MonoBehaviour
    {
        /// <summary>Private fixed-size timestamp echo used only to prove injected transport delay in this validation executable.</summary>
        public struct ProbeEcho : IBroadcast { public long Timestamp; public uint Sequence; }
        [SerializeField, Tooltip("Private fixture's local profile.")] private MultiplayerNetworkProfile _local = null;
        [SerializeField, Tooltip("Private fixture's optional Steam profile; used for native-off gating only.")] private MultiplayerNetworkProfile _steam = null;
        /// <summary>Records one observed authoritative owner and settled position.</summary>
        [Serializable] private sealed class Position { public int owner; public float x, z; }
        /// <summary>Retains actual process observations, failures and cleanup evidence.</summary>
        [Serializable] private sealed class Receipt
        {
            public bool controlEcho, bulkEcho, realtimeEcho, backendExclusive, godDisable;
            public bool success, developmentBuild, hostAuthority, bootstrapOwned, bootstrapRetained, cleanup, wasConnected, predictedLocally, captured;
            public string role, state, result, error = "", unityVersion, transport = "Tugboat";
            public int maximumPlayers, maximumObserved, reconciliations, rttSamples, maximumPacketBytes;
            public double rttP95, rttVariationP95, probeEchoP95 = -1, firstLocalResponseMilliseconds = -1, seconds, receivedBytes, receivedPackets;
            public long rawFrameworkRtt;
            public int probeEchoSamples;
            public float maximumCorrectionMetres;
            public Position[] positions;
        }
        private Receipt _receipt;
        private MultiplayerSessionService _session;
        private string _output, _role;
        private long _capture, _end;
        private double _start, _cleanupAt, _inputAt, _reconnectAt;
        private int _phase, _expected;
        private float _latency, _loss, _jitter;
        private bool _expectFailure, _inputSent, _reconnect, _reconnected;
        private Vector3 _inputPosition;
        private CoopPredictedPawn _owner;
        private AsyncOperation _contentOperation;
        private int _contentPhase;
        private readonly LatencyWindow _echoLatency = new LatencyWindow();
        private double _nextEcho;
        private uint _echoSequence;
        private bool _messagesSent;
        private int _applicationMessages;

        /// <summary>Captures explicit probe arguments and rejects unsupported adverse-test builds.</summary>
        private void Start()
        {
            _role = Arg("--coop-role", "client"); _output = Arg("--coop-out", "C:/Dev/MP2E/Unassigned.json");
            _capture = long.Parse(Arg("--coop-capture", "0"), CultureInfo.InvariantCulture); _end = _capture + 3000;
            _expected = int.Parse(Arg("--coop-expected", "2"), CultureInfo.InvariantCulture);
            _latency = float.Parse(Arg("--coop-latency", "0"), CultureInfo.InvariantCulture); _loss = float.Parse(Arg("--coop-loss", "0"), CultureInfo.InvariantCulture); _jitter = float.Parse(Arg("--coop-jitter", "0"), CultureInfo.InvariantCulture);
            _expectFailure = Arg("--coop-failure", "0") == "1"; _reconnect = Arg("--coop-reconnect", "0") == "1";
            _receipt = new Receipt { role = _role, unityVersion = Application.unityVersion, developmentBuild = Debug.isDebugBuild }; _start = Time.realtimeSinceStartupAsDouble;
            if ((_latency > 0 || _loss > 0) && !Debug.isDebugBuild) throw new InvalidOperationException("FishNet's simulator requires an actual development player. No adverse-condition pass may be claimed from a production build.");
            Application.targetFrameRate = 120; QualitySettings.vSyncCount = 0;
        }
        /// <summary>Runs the bounded private validation state machine without desktop input.</summary>
        private void Update()
        { if (_receipt == null) return; try { Step(); } catch (Exception error) { _receipt.error = error.ToString(); Finish(false); } }
        /// <summary>Coordinates explicit sessions, owner movement, content retention and teardown.</summary>
        private void Step()
        {
            double elapsed = Time.realtimeSinceStartupAsDouble - _start; long now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            if (_phase == 0)
            {
                if (elapsed < 1) return;
                if (BrickHost.Current == null || !BrickHost.Current.TryGet<IGameForgeMultiplayerService>(out var capability)) { if (elapsed > 10) throw new InvalidOperationException("God did not provide Multiplayer."); return; }
                var settings = capability.Configuration;
                settings.cooperative.maximumPlayers = int.Parse(Arg("--coop-capacity", "8"), CultureInfo.InvariantCulture);
                BrickHost.Current.SetEnabled(MultiplayerBrick.PackageId, false);
                BrickHost.Current.Settings.Save(MultiplayerBrick.PackageId, settings);
                BrickHost.Current.SetEnabled(MultiplayerBrick.PackageId, true);
                if (_role == "steam_gate")
                {
                    _session = new MultiplayerSessionService(settings);
                    try { _session.Host(_steam); } catch (InvalidOperationException error) { _receipt.result = error.Message; _receipt.success = error.Message.Contains("matching local/Steam") && _session.Manager == null; }
                    _receipt.captured = true; _receipt.wasConnected = false; _phase = 2; _cleanupAt = elapsed; return;
                }
                MultiplayerNetworkProfile profile = _local;
                if (_role == "mismatch") { profile = Instantiate(_local); JsonUtility.FromJsonOverwrite("{\"_compatibilityId\":\"incompatible_probe\"}", profile); }
                ushort port = ushort.Parse(Arg("--coop-port", "17770"), CultureInfo.InvariantCulture);
                var controlsRoot = new GameObject("UI_Multiplayer_ProbeControls");
                SceneManager.MoveGameObjectToScene(controlsRoot, ForgeBootstrap.RequireOwnershipScene());
                var controls = controlsRoot.AddComponent<MultiplayerSessionControls>(); controls.Configure(profile, "127.0.0.1", port);
                if (_role == "host") controls.Host(); else controls.Join();
                _session = controls.Session ?? throw new InvalidOperationException(controls.LastAction);
                if (!_session.Manager) throw new InvalidOperationException(controls.LastAction);
                _session.Connection.Message += ApplicationMessage;
                try { new MultiplayerSessionService(settings).Host(profile, port); }
                catch (InvalidOperationException) { _receipt.backendExclusive = MultiplayerBackendRegistry.Current == _session; }
                _receipt.bootstrapOwned = _session.Manager.gameObject.scene.name == "SCN_BigBang";
                // Bound this multi-process fixture's rendering/worker load without changing the production transport profile.
                _session.Manager.ClientManager.SetFrameRate(120); _session.Manager.ServerManager.SetFrameRate(120);
                var simulator = _session.Manager.TransportManager.LatencySimulator;
                simulator.SetLatency((long)_latency); simulator.SetPacketLoss(_loss); simulator.SetOutOfOrder(_loss * .5); simulator.SetEnabled(_latency > 0 || _loss > 0);
                if (_latency > 0 || _loss > 0)
                { _session.Manager.ServerManager.RegisterBroadcast<ProbeEcho>(Echo); _session.Manager.ClientManager.RegisterBroadcast<ProbeEcho>(ReceiveEcho); }
                _reconnectAt = elapsed + 8; _phase = 1;
            }
            if (_phase == 1)
            {
                if (_session.State == COOP_SESSION_STATE.FAILED)
                {
                    _receipt.state = "FAILED"; _receipt.result = _session.Result; _receipt.captured = true;
                    _receipt.success = _expectFailure && (_role == "mismatch" || _receipt.wasConnected || _role == "client");
                    _phase = 2; _cleanupAt = elapsed + .5; return;
                }
                if (_reconnect && _reconnected && _session.State == COOP_SESSION_STATE.IDLE)
                {
                    if (elapsed < _reconnectAt) return;
                    _session.Join(_local, "127.0.0.1", ushort.Parse(Arg("--coop-port", "17770")));
                    _session.Connection.Message += ApplicationMessage; _messagesSent = false; _receipt.controlEcho = _receipt.bulkEcho = _receipt.realtimeEcho = false; _reconnect = false;
                }
                if (_session.IsConnected && !_session.HasHostAuthority && !_messagesSent)
                {
                    _messagesSent = true;
                    _session.Connection.Send(-1, 1, new byte[] { 1, 2, 3 }, MULTIPLAYER_LANE.CONTROL);
                    var bulk = new byte[8192]; for (int index = 0; index < bulk.Length; index++) bulk[index] = (byte)(index * 31);
                    _session.Connection.Send(-1, 2, bulk, MULTIPLAYER_LANE.BULK);
                    _session.Connection.Send(-1, 3, new byte[] { 43 }, MULTIPLAYER_LANE.REALTIME);
                }
                if (elapsed > 6 && _contentPhase == 0 && _session.IsConnected)
                { _contentOperation = SceneManager.UnloadSceneAsync("SCN_DevPlayground"); _contentPhase = 1; }
                if (_contentPhase == 1 && (_contentOperation == null || _contentOperation.isDone))
                { _contentOperation = SceneManager.LoadSceneAsync("Assets/_Project/Scenes/Test/SCN_DevPlayground.unity", LoadSceneMode.Additive); _contentPhase = 2; }
                if (_contentPhase == 2 && _contentOperation.isDone)
                { SceneManager.SetActiveScene(SceneManager.GetSceneByName("SCN_DevPlayground")); _receipt.bootstrapRetained = _session.Manager.gameObject.scene.name == "SCN_BigBang" && _session.IsConnected; _contentPhase = 3; }
                _receipt.wasConnected |= _session.IsConnected; _receipt.maximumPlayers = Math.Max(_receipt.maximumPlayers, _session.AdmittedPlayers);
                if ((_latency > 0 || _loss > 0) && _session.IsConnected && elapsed >= _nextEcho)
                { _nextEcho = elapsed + 1; _session.Manager.ClientManager.Broadcast(new ProbeEcho { Timestamp = System.Diagnostics.Stopwatch.GetTimestamp(), Sequence = ++_echoSequence }, Channel.Unreliable); }
                int observed = _session.Manager.ClientManager.Objects.Spawned.Count; _receipt.maximumObserved = Math.Max(_receipt.maximumObserved, observed);
                if (!_owner || !_owner.IsOwner)
                    foreach (var pair in _session.Manager.ClientManager.Objects.Spawned) if (pair.Value.TryGetComponent<CoopPredictedPawn>(out var pawn) && pawn.IsOwner) { _owner = pawn; break; }
                if (_jitter > 0) _session.Manager.TransportManager.LatencySimulator.SetLatency((long)Math.Max(0, _latency + (((int)(elapsed * 2) & 1) == 0 ? _jitter : -_jitter)));
                if (_owner && _session.IsConnected)
                {
                    Vector2 direction = now < _capture - 4000 ? ((_owner.OwnerId & 1) == 0 ? Vector2.right : Vector2.up) : Vector2.zero;
                    if (!_inputSent && direction != Vector2.zero) { _inputSent = true; _inputAt = Time.realtimeSinceStartupAsDouble; _inputPosition = _owner.transform.position; }
                    _owner.SubmitInput(direction);
                    if (_inputSent && !_receipt.predictedLocally && Vector3.Distance(_inputPosition, _owner.transform.position) > .01f)
                    { _receipt.predictedLocally = true; _receipt.firstLocalResponseMilliseconds = (Time.realtimeSinceStartupAsDouble - _inputAt) * 1000; }
                }
                if (_reconnect && !_reconnected && elapsed > _reconnectAt && _session.IsConnected) { _session.Leave(); _reconnected = true; _reconnectAt = elapsed + .5; return; }
                if (now >= _capture && !_receipt.captured)
                {
                    Capture(elapsed);
                    if (Arg("--coop-god-stop", "0") == "1")
                    {
                        bool baseline = MeetsExpectedOutcome();
                        BrickHost.Current.SetEnabled(MultiplayerBrick.PackageId, false);
                        _receipt.godDisable = _session.State == COOP_SESSION_STATE.DISPOSED && MultiplayerBackendRegistry.Current == null && ForgeDiagnostics.Network == null;
                        _receipt.success = baseline && _receipt.godDisable; _phase = 2; _cleanupAt = elapsed + .5; return;
                    }
                }
                if (now >= _end)
                {
                    if (!_receipt.captured) Capture(elapsed);
                    _receipt.success = MeetsExpectedOutcome();
                    _session.Leave(); _phase = 2; _cleanupAt = elapsed + .5;
                }
            }
            if (_phase == 2 && elapsed >= _cleanupAt)
            {
                _session.Dispose(); BrickHost.Shutdown(); _phase = 3; _cleanupAt = elapsed + .5;
            }
            if (_phase == 3 && elapsed >= _cleanupAt)
            {
                _receipt.cleanup = NetworkManager.Instances.Count == 0 && string.IsNullOrEmpty(_session.CleanupFailure) && ForgeDiagnostics.Network == null;
                if (!string.IsNullOrEmpty(_session.CleanupFailure)) _receipt.error = _session.CleanupFailure;
                _receipt.success &= _receipt.cleanup; Finish(_receipt.success);
            }
        }
        /// <summary>Checks observed behavior with unreliable realtime delivery remaining best-effort under injected loss.</summary>
        private bool MeetsExpectedOutcome() => _expectFailure ? _session.State == COOP_SESSION_STATE.FAILED :
            _receipt.wasConnected && _receipt.maximumObserved >= _expected && _receipt.predictedLocally && _receipt.bootstrapRetained && _receipt.backendExclusive &&
            (_role == "host" ? _applicationMessages >= (_loss > 0 ? 2 : 3) * (_expected - 1) : _receipt.controlEcho && _receipt.bulkEcho && (_loss > 0 || _receipt.realtimeEcho)) &&
            (_role == "host" || _receipt.reconciliations > 0) && (_role != "host" || _receipt.maximumPlayers >= _expected);
        /// <summary>Exercises all general protocol lanes alongside cooperative prediction on real remote peers.</summary>
        private void ApplicationMessage(int peer, ushort operation, byte[] payload)
        {
            if (operation == 1 && (payload.Length != 3 || payload[0] != 1 || payload[2] != 3)) throw new InvalidOperationException("Control payload changed.");
            if (operation == 2)
            {
                if (payload.Length != 8192) throw new InvalidOperationException("Bulk payload length changed.");
                for (int index = 0; index < payload.Length; index++) if (payload[index] != (byte)(index * 31)) throw new InvalidOperationException("Bulk payload changed.");
            }
            _applicationMessages++;
            if (_session.HasHostAuthority) _session.Connection.Send(peer, operation, payload, operation == 1 ? MULTIPLAYER_LANE.CONTROL : operation == 2 ? MULTIPLAYER_LANE.BULK : MULTIPLAYER_LANE.REALTIME);
            else { _receipt.controlEcho |= operation == 1; _receipt.bulkEcho |= operation == 2; _receipt.realtimeEcho |= operation == 3; }
        }
        /// <summary>Captures settled state and actual delivered-network observations.</summary>
        private void Capture(double elapsed)
        {
            _receipt.captured = true; _receipt.seconds = elapsed; _receipt.hostAuthority = _session.HasHostAuthority; _receipt.state = _session.State.ToString(); _receipt.result = _session.Result;
            var latency = _session.Latency; _receipt.rttSamples = latency.Count; _receipt.rttP95 = latency.HasSamples ? latency.P95Milliseconds : -1; _receipt.rttVariationP95 = latency.HasVariation ? latency.P95VariationMilliseconds : -1;
            _receipt.receivedBytes = _session.ClientReceivedBytes; _receipt.receivedPackets = _session.ClientReceivedPackets; _receipt.maximumPacketBytes = _session.MaximumReceivedPacketBytes;
            _receipt.rawFrameworkRtt = _session.Manager.TimeManager.RoundTripTime;
            var echo = _echoLatency.Read(); _receipt.probeEchoSamples = echo.Count; _receipt.probeEchoP95 = echo.HasSamples ? echo.P95Milliseconds : -1;
            if (_owner) { _receipt.reconciliations = (int)_owner.Reconciliations; _receipt.maximumCorrectionMetres = _owner.MaximumCorrectionMetres; }
            var positions = new List<Position>();
            foreach (var pair in _session.Manager.ClientManager.Objects.Spawned) positions.Add(new Position { owner = pair.Value.OwnerId, x = pair.Value.transform.position.x, z = pair.Value.transform.position.z });
            positions.Sort((left, right) => left.owner.CompareTo(right.owner)); _receipt.positions = positions.ToArray();
        }
        /// <summary>Writes this process receipt and exits with its actual result.</summary>
        private void Finish(bool success)
        {
            if (_phase == 4) return; _phase = 4; _receipt.success = success;
            Directory.CreateDirectory(Path.GetDirectoryName(_output)); File.WriteAllText(_output, JsonUtility.ToJson(_receipt, true));
            Application.Quit(success ? 0 : 1);
        }
        /// <summary>Reads one explicitly supplied probe argument with a documented default.</summary>
        private static string Arg(string key, string fallback)
        { string[] arguments = Environment.GetCommandLineArgs(); for (int i = 0; i < arguments.Length - 1; i++) if (arguments[i] == key) return arguments[i + 1]; return fallback; }
        /// <summary>Echoes a private timestamp only inside the adverse validation executable.</summary>
        private void Echo(NetworkConnection connection, ProbeEcho value, Channel channel) => _session.Manager.ServerManager.Broadcast(connection, value, true, Channel.Unreliable);
        /// <summary>Measures delivered probe delay independently of configured simulator values.</summary>
        private void ReceiveEcho(ProbeEcho value, Channel channel)
        {
            if (value.Sequence != _echoSequence) return;
            double milliseconds = (System.Diagnostics.Stopwatch.GetTimestamp() - value.Timestamp) * 1000d / System.Diagnostics.Stopwatch.Frequency;
            if (milliseconds >= 0 && milliseconds <= 5000) _echoLatency.Record(milliseconds);
        }
    }
}
