// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using Geurts.GameForge.God;
using Geurts.GameForge.Multiplayer.FishNet;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Geurts.GameForge.Multiplayer.Tests
{
    /// <summary>Exercises the real no-code owner, God disable/restart, generic recipe and lossy Tugboat sockets in a disposable fixture.</summary>
    public sealed class MultiplayerSessionControllerTests
    {
        private MultiplayerSessionController _host;
        private MultiplayerSessionRuntime _clientRuntime;
        private MultiplayerConnection _client;
        private Scene _ownership;
        private int _port;
        private readonly List<MultiplayerSessionSnapshot> _observations = new List<MultiplayerSessionSnapshot>();
        private IDisposable _recipe;

        /// <summary>Uses only explicitly created native fixture assets and leaves Steam inactive.</summary>
        [UnitySetUp]
        public IEnumerator Prepare()
        {
            var arguments = Environment.GetCommandLineArgs();
            if (Array.IndexOf(arguments, "-geurts-multiplayer-fixture") < 0 || Array.IndexOf(arguments, "-disable-audio") < 0)
                Assert.Ignore("Requires the documented disposable silent Multiplayer fixture.");
            var bootstrap = SceneManager.GetSceneByName("SCN_BigBang");
            if (!bootstrap.isLoaded) yield return SceneManager.LoadSceneAsync("SCN_BigBang", LoadSceneMode.Additive);
            _ownership = ForgeBootstrap.RequireOwnershipScene();
            using (var listener = new UdpClient(0)) _port = ((IPEndPoint)listener.Client.LocalEndPoint).Port;
            BrickHost.Current.SetEnabled(MultiplayerBrick.PackageId, false);
            BrickHost.Current.Settings.Save(MultiplayerBrick.PackageId, new MultiplayerSettings { localPort = _port });
            BrickHost.Current.SetEnabled(MultiplayerBrick.PackageId, true);
            var root = new GameObject("CTRL_Multiplayer_Qualification"); SceneManager.MoveGameObjectToScene(root, _ownership);
            _host = root.AddComponent<MultiplayerSessionController>();
            var configuration = Resources.Load<MultiplayerNetworkConfiguration>("GeurtsMultiplayer/DATA_Multiplayer_Qualification");
            var protocol = Resources.Load<MultiplayerProtocolDefinition>("GeurtsMultiplayer/DATA_Multiplayer_Protocol");
            Assert.That(configuration, Is.Not.Null); Assert.That(protocol, Is.Not.Null);
            _host.Configure(configuration, protocol, 41001, "127.0.0.1", 12);
            var type = Type.GetType("Geurts.GameForge.Multiplayer.Examples.GameMultiplayerStatusBinding, Geurts.GameForge.Multiplayer.Recipe", true);
            _recipe = (IDisposable)Activator.CreateInstance(type, new object[] { (Action<MultiplayerSessionSnapshot>)_observations.Add });
        }

        /// <summary>Starts real clients through the same generic runtime used by games, without claiming another God backend.</summary>
        private void StartClient()
        {
            var configuration = Resources.Load<MultiplayerNetworkConfiguration>("GeurtsMultiplayer/DATA_Multiplayer_Qualification");
            var protocol = Resources.Load<MultiplayerProtocolDefinition>("GeurtsMultiplayer/DATA_Multiplayer_Protocol");
            _clientRuntime = new MultiplayerSessionRuntime(configuration, new MultiplayerSettings { localPort = _port }, 12);
            _client = _clientRuntime.CreateConnection(_ownership, 41001, protocol.CreateContract());
            Assert.That(_client.StartClient("127.0.0.1"), Is.True);
        }

        /// <summary>Verifies Host includes its authenticated local client, duplicate starts preserve it, module disable releases sockets, and restart uses retained settings.</summary>
        [UnityTest]
        public IEnumerator NoCodeHostJoinsDisablesAndRestartsThroughGod()
        {
            _host.Host();
            double deadline = Time.realtimeSinceStartupAsDouble + 12;
            while (_host.Snapshot.Status == MULTIPLAYER_STATUS.CONNECTING && Time.realtimeSinceStartupAsDouble < deadline) yield return null;
            Assert.That(_host.Snapshot.Status, Is.EqualTo(MULTIPLAYER_STATUS.CONNECTED), _host.Snapshot.StatusMessage);
            Assert.That(_host.Manager.IsClientStarted && _host.Manager.IsServerStarted, Is.True);
            var manager = _host.Manager; _host.Host(); Assert.That(_host.Manager, Is.SameAs(manager));
            StartClient(); deadline = Time.realtimeSinceStartupAsDouble + 12;
            while (_host.Manager.ServerManager.Clients.Count < 2 && Time.realtimeSinceStartupAsDouble < deadline) yield return null;
            Assert.That(_host.Manager.ServerManager.Clients.Count, Is.EqualTo(2));
            Assert.That(_observations.Exists(snapshot => snapshot.Status == MULTIPLAYER_STATUS.CONNECTED && snapshot.Role == MULTIPLAYER_ROLE.HOST), Is.True);
            BrickHost.Current.SetEnabled(MultiplayerBrick.PackageId, false);
            Assert.That(_host.Manager, Is.Null); Assert.That(MultiplayerBackendRegistry.Current, Is.Null);
            yield return null;
            using (var socket = new UdpClient(AddressFamily.InterNetwork))
            { socket.ExclusiveAddressUse = true; socket.Client.Bind(new IPEndPoint(IPAddress.Loopback, _port)); }
            _clientRuntime.Dispose(); _clientRuntime = null; _client = null;
            BrickHost.Current.SetEnabled(MultiplayerBrick.PackageId, true);
            _host.Host(); deadline = Time.realtimeSinceStartupAsDouble + 12;
            while (_host.Snapshot.Status == MULTIPLAYER_STATUS.CONNECTING && Time.realtimeSinceStartupAsDouble < deadline) yield return null;
            Assert.That(_host.Snapshot.Status, Is.EqualTo(MULTIPLAYER_STATUS.CONNECTED), _host.Snapshot.StatusMessage);
            Assert.That(BrickHost.Current.Settings.Load<MultiplayerSettings>(MultiplayerBrick.PackageId).localPort, Is.EqualTo(_port));
        }

        /// <summary>Exercises the public no-code Join path, host loss cleanup and explicit reconnect with retained configuration.</summary>
        [UnityTest]
        public IEnumerator NoCodeJoinReportsHostLossAndReconnects()
        {
            var configuration = Resources.Load<MultiplayerNetworkConfiguration>("GeurtsMultiplayer/DATA_Multiplayer_Qualification");
            var protocol = Resources.Load<MultiplayerProtocolDefinition>("GeurtsMultiplayer/DATA_Multiplayer_Protocol");
            for (int attempt = 0; attempt < 2; attempt++)
            {
                _clientRuntime = new MultiplayerSessionRuntime(configuration, new MultiplayerSettings { localPort = _port }, 12);
                _client = _clientRuntime.CreateConnection(_ownership, 41001, protocol.CreateContract());
                Assert.That(_client.StartHost(), Is.True);
                _host.Join(); double deadline = Time.realtimeSinceStartupAsDouble + 12;
                while (_host.Snapshot.Status == MULTIPLAYER_STATUS.CONNECTING && Time.realtimeSinceStartupAsDouble < deadline) yield return null;
                Assert.That(_host.Snapshot.Status, Is.EqualTo(MULTIPLAYER_STATUS.CONNECTED), _host.StatusMessage);
                Assert.That(_host.Snapshot.Role, Is.EqualTo(MULTIPLAYER_ROLE.CLIENT));
                Assert.That(_host.Manager.IsServerStarted, Is.False);
                _clientRuntime.Dispose(); _clientRuntime = null; _client = null;
                deadline = Time.realtimeSinceStartupAsDouble + 12;
                while (_host.Snapshot.Status != MULTIPLAYER_STATUS.FAILED && Time.realtimeSinceStartupAsDouble < deadline) yield return null;
                Assert.That(_host.Snapshot.Status, Is.EqualTo(MULTIPLAYER_STATUS.FAILED));
                Assert.That(_host.Manager, Is.Null); Assert.That(MultiplayerBackendRegistry.Current, Is.Null);
                Assert.That(_host.StatusMessage, Is.Not.Empty);
                yield return null;
            }
            Assert.That(_observations.Exists(snapshot => snapshot.Role == MULTIPLAYER_ROLE.CLIENT && snapshot.Status == MULTIPLAYER_STATUS.CONNECTED), Is.True);
        }

        /// <summary>Measures real socket delivery and verifies control priority, selective bulk repair and protocol rejection under packet loss.</summary>
        [UnityTest]
        public IEnumerator GenericProtocolPreservesControlDuringLossyBulk()
        {
            _host.Host(); StartClient();
            byte[] received = null; bool control = false, authenticated = false; double controlAt = 0, bulkAt = 0;
            _client.PeerConnected += (identifier, identity) => authenticated = true;
            _client.Message += (identifier, operation, bytes) =>
            {
                if (operation == 1) { control = true; controlAt = Time.realtimeSinceStartupAsDouble; }
                if (operation == 2) { received = bytes; bulkAt = Time.realtimeSinceStartupAsDouble; }
            };
            double deadline = Time.realtimeSinceStartupAsDouble + 12;
            while (!authenticated && Time.realtimeSinceStartupAsDouble < deadline) yield return null;
            Assert.That(authenticated, Is.True);
            int peer = _clientRuntime.Manager.ClientManager.Connection.ClientId;
            Assert.That(peer, Is.GreaterThanOrEqualTo(0));
            _host.Manager.TransportManager.LatencySimulator.SetEnabled(true);
            _host.Manager.TransportManager.LatencySimulator.SetLatency(25);
            _host.Manager.TransportManager.LatencySimulator.SetPacketLoss(.2);
            var payload = new byte[60000]; new System.Random(18).NextBytes(payload);
            _host.Connection.Send(peer, 2, payload, MULTIPLAYER_LANE.BULK);
            _host.Connection.Send(peer, 1, new byte[] { 5 }, MULTIPLAYER_LANE.CONTROL);
            Assert.Throws<System.IO.InvalidDataException>(() => _client.Send(-1, 2, new byte[1], MULTIPLAYER_LANE.BULK));
            deadline = Time.realtimeSinceStartupAsDouble + 12;
            while ((!control || received == null || _host.Connection.BulkBytes != 0) && Time.realtimeSinceStartupAsDouble < deadline) yield return null;
            Assert.That(control, Is.True); Assert.That(received, Is.EqualTo(payload));
            Assert.That(controlAt, Is.LessThan(bulkAt), "Reliable control must not wait for bulk repair.");
            Assert.That(_host.Connection.BulkBytes, Is.Zero); Assert.That(_host.Connection.BulkRetries, Is.GreaterThan(0));
            TestContext.WriteLine("REAL_TUGBOAT transferred=" + payload.Length + " protocol_sent=" + _host.Connection.SentBytes + " retries=" + _host.Connection.BulkRetries);
        }

        /// <summary>Ensures expected startup failures preserve other backends, defaults and a reusable stopped controller.</summary>
        [UnityTest]
        public IEnumerator InvalidConfigurationNeverClaimsOrStartsNetworking()
        {
            _host.Configure(null, null, 0); _host.Join();
            Assert.That(_host.Snapshot.Status, Is.EqualTo(MULTIPLAYER_STATUS.FAILED));
            Assert.That(_host.Manager, Is.Null); Assert.That(MultiplayerBackendRegistry.Current, Is.Null);
            Assert.That(BrickHost.Current.Settings.Load<MultiplayerSettings>(MultiplayerBrick.PackageId).steamNetworking, Is.False);
            yield return null;
        }

        /// <summary>Releases only owned test resources while retaining bootstrap and fixture input assets.</summary>
        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            _recipe?.Dispose(); _recipe = null; _observations.Clear();
            _clientRuntime?.Dispose(); _clientRuntime = null; _client = null;
            if (_host) { _host.Stop(); UnityEngine.Object.Destroy(_host.gameObject); } _host = null;
            BrickHost.Current.SetEnabled(MultiplayerBrick.PackageId, true);
            yield return null;
        }
    }
}
