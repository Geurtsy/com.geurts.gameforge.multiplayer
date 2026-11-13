// IMPORTANT: Follow GeurtsTechnicalTechnique and GeurtsFolderStructureTechnique.
using System;
using System.Collections;
using System.IO;
using Geurts.GameForge.God;
using Geurts.GameForge.Multiplayer;
using Geurts.GameForge.Multiplayer.FishNet;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Explicit silent, bounded two-process qualification; never activated during normal game startup.</summary>
public sealed class MultiplayerPlayerProbe : MonoBehaviour
{
    private MultiplayerSessionController _controller;
    private bool _answered, _finished;
    private double _started, _roundTrip;
    private string _role, _output;

    /// <summary>Starts only for a built qualification player with its explicit silent test arguments.</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void StartExplicitProbe()
    {
        var arguments = Environment.GetCommandLineArgs();
        if (Application.isEditor || Array.IndexOf(arguments, "-geurts-multiplayer-fixture") < 0 || Array.IndexOf(arguments, "-disable-audio") < 0) return;
        var root = new GameObject("CTRL_Multiplayer_PlayerProbe"); SceneManager.MoveGameObjectToScene(root, ForgeBootstrap.RequireOwnershipScene());
        root.AddComponent<MultiplayerPlayerProbe>();
    }

    /// <summary>Uses the same no-code controller, actual sockets and public protocol to round-trip a client request.</summary>
    private IEnumerator Start()
    {
        var args = Environment.GetCommandLineArgs();
        _role = Value(args, "-geurts-role"); _output = Value(args, "-geurts-output");
        if ((_role != "host" && _role != "client") || !Path.IsPathRooted(_output)) { Application.Quit(2); yield break; }
        _started = Time.realtimeSinceStartupAsDouble;
        Application.targetFrameRate = 60; Application.runInBackground = true;
        BrickHost.Current.SetEnabled(MultiplayerBrick.PackageId, false);
        BrickHost.Current.Settings.Save(MultiplayerBrick.PackageId, new MultiplayerSettings { localPort = int.Parse(Value(args, "-geurts-port")) });
        BrickHost.Current.SetEnabled(MultiplayerBrick.PackageId, true);
        _controller = UnityEngine.Object.FindAnyObjectByType<MultiplayerSessionController>();
        if (!_controller) { Finish(false, "No authored bootstrap controller."); yield break; }
        if (_role == "host") _controller.Host(); else _controller.Join();
        while (_controller.Snapshot.Status == MULTIPLAYER_STATUS.CONNECTING && Time.realtimeSinceStartupAsDouble - _started < 20) yield return null;
        if (_controller.Snapshot.Status != MULTIPLAYER_STATUS.CONNECTED) { Finish(false, _controller.StatusMessage); yield break; }
        _controller.Connection.Message += Message;
        if (_role == "client") { _roundTrip = Time.realtimeSinceStartupAsDouble; _controller.Connection.Send(-1, 1, new byte[] { 42 }, MULTIPLAYER_LANE.CONTROL); }
        while (!_answered && Time.realtimeSinceStartupAsDouble - _started < 25) yield return null;
        if (!_answered) { Finish(false, "Client round-trip timed out."); yield break; }
        var content = SceneManager.LoadSceneAsync("SCN_DevPlayground", LoadSceneMode.Additive); yield return content;
        if (_controller.gameObject.scene.name != "SCN_BigBang" || _controller.Snapshot.Status != MULTIPLAYER_STATUS.CONNECTED)
        { Finish(false, "Bootstrap session was not retained through content loading."); yield break; }
        if (_role == "host")
        {
            // Keep the authoritative host alive while its remote client checks retained ownership and leaves.
            double deadline = Time.realtimeSinceStartupAsDouble + 5;
            while (_controller.Manager.ServerManager.Clients.Count > 1 && Time.realtimeSinceStartupAsDouble < deadline) yield return null;
        }
        Finish(true, "Authenticated client-host request/echo, additive content ownership and Stop cleanup passed.");
    }

    /// <summary>Echoes only the known bounded qualification payload, never arbitrary game mutation.</summary>
    private void Message(int peer, ushort operation, byte[] bytes)
    {
        if (operation != 1 || bytes.Length != 1 || bytes[0] != 42) return;
        if (_role == "host") { _controller.Connection.Send(peer, 1, bytes, MULTIPLAYER_LANE.CONTROL); _answered = true; }
        else { _roundTrip = (Time.realtimeSinceStartupAsDouble - _roundTrip) * 1000; _answered = true; }
    }

    /// <summary>Persists a bounded result in the caller's explicit evidence path and stops only its own session.</summary>
    private void Finish(bool passed, string detail)
    {
        if (_finished) return; _finished = true;
        int players = _controller && _controller.Manager ? _controller.Manager.ServerManager.Clients.Count : 0;
        if (_controller) _controller.Stop();
        bool released = !_controller || !_controller.Manager && MultiplayerBackendRegistry.Current == null;
        File.WriteAllText(_output, JsonUtility.ToJson(new Result { role = _role, passed = passed && released, detail = detail,
            cleanup = released, playerCountBeforeStop = players, roundTripMilliseconds = _role == "client" ? _roundTrip : 0,
            backend = "Windows x64 Mono", transport = "Tugboat", elapsedSeconds = Time.realtimeSinceStartupAsDouble - _started }));
        Application.Quit(passed && released ? 0 : 1);
    }

    /// <summary>Reads only the explicit qualification argument, never Steam credentials or account data.</summary>
    private static string Value(string[] args, string key) { int index = Array.IndexOf(args, key); return index >= 0 && index + 1 < args.Length ? args[index + 1] : ""; }
    [Serializable] private sealed class Result { public string role, detail, backend, transport; public bool passed, cleanup; public int playerCountBeforeStop; public double roundTripMilliseconds, elapsedSeconds; }
}
