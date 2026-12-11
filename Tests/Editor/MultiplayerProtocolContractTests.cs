// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.IO;
using Geurts.GameForge.Multiplayer;
using NUnit.Framework;

namespace Geurts.GameForge.Multiplayer.Tests
{
    /// <summary>Validates an unrelated game's operation table without a Dreadvault payload or native AppID.</summary>
    public sealed class MultiplayerProtocolContractTests
    {
        /// <summary>Defines a minimal generic client-intent and host-state protocol.</summary>
        private static MultiplayerProtocolContract Protocol() => new MultiplayerProtocolContract(new[] {
            new MultiplayerMessageContract(410, MULTIPLAYER_LANE.REALTIME, 32, MULTIPLAYER_DIRECTION.CLIENT_INTENT),
            new MultiplayerMessageContract(420, MULTIPLAYER_LANE.CONTROL, 128, MULTIPLAYER_DIRECTION.HOST_STATE) });
        /// <summary>Accepts only the declared direction, lane, operation and payload limit.</summary>
        [TestCase(410, MULTIPLAYER_LANE.REALTIME, 32, false, true)]
        [TestCase(420, MULTIPLAYER_LANE.CONTROL, 128, true, true)]
        [TestCase(410, MULTIPLAYER_LANE.REALTIME, 32, true, false)]
        [TestCase(420, MULTIPLAYER_LANE.CONTROL, 128, false, false)]
        [TestCase(410, MULTIPLAYER_LANE.CONTROL, 32, false, false)]
        [TestCase(410, MULTIPLAYER_LANE.REALTIME, 33, false, false)]
        [TestCase(430, MULTIPLAYER_LANE.CONTROL, 1, false, false)]
        public void ApplicationContractRejectsInvalidIntent(int operation, MULTIPLAYER_LANE lane, int bytes, bool host, bool valid)
        {
            var protocol = Protocol();
            if (valid) Assert.DoesNotThrow(() => protocol.Validate((ushort)operation, lane, bytes, host));
            else Assert.Throws<InvalidDataException>(() => protocol.Validate((ushort)operation, lane, bytes, host));
        }
        /// <summary>Rejects ambiguous operation tables and the reserved repair operation.</summary>
        [Test]
        public void ReservedAndDuplicateOperationsCannotEnterAnApplicationContract()
        {
            Assert.Throws<ArgumentException>(() => new MultiplayerMessageContract(ushort.MaxValue, MULTIPLAYER_LANE.CONTROL, 1));
            var message = new MultiplayerMessageContract(410, MULTIPLAYER_LANE.CONTROL, 1);
            Assert.Throws<ArgumentException>(() => new MultiplayerProtocolContract(new[] { message, message }));
        }

        /// <summary>Keeps incomplete messages through their exact deadline and releases the correct lane budget afterward.</summary>
        [Test]
        public void IncompleteMessagesRetainTheirOriginalLaneDeadlines()
        {
            var reassembler = new MultiplayerReassembler();
            var payload = new byte[MultiplayerPacketCodec.FragmentBytes + 1];
            var control = Packet(MULTIPLAYER_LANE.CONTROL, 1, payload, 0);
            var bulk = Packet(MULTIPLAYER_LANE.BULK, 2, payload, 0);
            Assert.That(reassembler.Add(control, 20), Is.Null);
            Assert.That(reassembler.Add(bulk, 20), Is.Null);

            // A repeat of the first fragment at the deadline does not extend it.
            Assert.That(reassembler.Add(control, 23), Is.Null);
            Assert.That(reassembler.Add(bulk, 23), Is.Null);
            Assert.That(reassembler.PendingCount, Is.EqualTo(2));
            Assert.That(reassembler.PendingBytes, Is.EqualTo(2 * payload.Length));
            reassembler.Add(Packet(MULTIPLAYER_LANE.CONTROL, 3, new byte[1], 0), 23.125);
            Assert.That(reassembler.PendingCount, Is.EqualTo(1));
            Assert.That(reassembler.PendingBytes, Is.EqualTo(payload.Length));
            reassembler.Add(Packet(MULTIPLAYER_LANE.CONTROL, 4, new byte[1], 0), 32);
            Assert.That(reassembler.PendingCount, Is.EqualTo(1));
            reassembler.Add(Packet(MULTIPLAYER_LANE.CONTROL, 5, new byte[1], 0), 32.125);
            Assert.That(reassembler.PendingCount, Is.Zero);
            Assert.That(reassembler.PendingBytes, Is.Zero);
        }

        /// <summary>Constructs a normal decoded fragment with owned fixture storage.</summary>
        private static MultiplayerPacket Packet(MULTIPLAYER_LANE lane, uint sequence, byte[] payload, int index)
        {
            const ulong session = 1;
            var bytes = new byte[MultiplayerPacketCodec.HeaderBytes + MultiplayerPacketCodec.FragmentBytes];
            int length = MultiplayerPacketCodec.Write(bytes, lane, 420, session, sequence, payload, index);
            return MultiplayerPacketCodec.Read(new ArraySegment<byte>(bytes, 0, length), session);
        }
    }
    /// <summary>Qualifies the actual Multiplayer native-owner adapter with injected SDK calls, never initializing Steam.</summary>
    public sealed class MultiplayerSteamOwnershipTests
    {
        /// <summary>Owns one cleanup callback and runs it at most once.</summary>
        private sealed class Cleanup : IDisposable
        {
            private Action _action;
            /// <summary>Retains the callback until this test resource is disposed.</summary>
            public Cleanup(Action action) { _action = action; }
            /// <summary>Releases the fixture resource once and clears its callback.</summary>
            public void Dispose() { var action = _action; _action = null; action?.Invoke(); }
        }

        /// <summary>Models a shared Steam session already owned by another provider.</summary>
        private sealed class ExistingOwner : Geurts.GameForge.God.IForgeNativeSessionSource
        {
            private readonly Action _pump, _stop;
            /// <summary>Binds the simulated provider's pump and shutdown callbacks.</summary>
            public ExistingOwner(Action pump, Action stop) { _pump = pump; _stop = stop; }
            public Geurts.GameForge.God.ForgeNativeSessionContext Context { get; private set; } =
                new Geurts.GameForge.God.ForgeNativeSessionContext("steam", "480", "123", true);
            /// <summary>Records a pump forwarded to this existing provider.</summary>
            public void Pump() { _pump(); }
            /// <summary>Records shutdown and clears the simulated native context.</summary>
            public void Dispose() { _stop(); Context = null; }
        }

        /// <summary>Uses only the adapter's explicit internal SDK seam; no native library, AppID file or account is required.</summary>
        private static Geurts.GameForge.Multiplayer.FishNet.MultiplayerSteamSession Create(
            Geurts.GameForge.God.IForgeNativeSessionRegistry registry, Func<bool> initialize,
            Func<uint> app, Func<ulong> account, Action pump, Action stop, Func<IDisposable> guard)
        {
            var constructor = typeof(Geurts.GameForge.Multiplayer.FishNet.MultiplayerSteamSession).GetConstructor(
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic, null,
                new[] { typeof(uint), typeof(Func<bool>), typeof(Func<uint>), typeof(Func<ulong>), typeof(Action), typeof(Action), typeof(Func<IDisposable>), typeof(Geurts.GameForge.God.IForgeNativeSessionRegistry) }, null);
            Assert.That(constructor, Is.Not.Null);
            try { return (Geurts.GameForge.Multiplayer.FishNet.MultiplayerSteamSession)constructor.Invoke(new object[] { (uint)480, initialize, app, account, pump, stop, guard, registry }); }
            catch (System.Reflection.TargetInvocationException error) { throw error.InnerException ?? error; }
        }

        /// <summary>Verifies both owner orders, one pump per frame and dependent cleanup before the single shutdown.</summary>
        [TestCase(true), TestCase(false)]
        public void SharedOwnerOrdersPumpOnceAndStopDependentsFirst(bool platformFirst)
        {
            int initialized = 0, pumped = 0, stopped = 0, guards = 0;
            var order = new System.Collections.Generic.List<string>();
            using var registry = new Geurts.GameForge.God.ForgeNativeSessionRegistry();
            Geurts.GameForge.God.ForgeNativeSessionLease peer = null;
            if (platformFirst)
            {
                peer = registry.Reserve("com.geurts.gameforge.steam", "steam", "480", new ExistingOwner(() => pumped++, () => { stopped++; order.Add("shutdown"); })); peer.Activate();
            }
            using var multiplayer = Create(registry, () => { initialized++; return true; }, () => 480, () => 123,
                () => pumped++, () => { stopped++; order.Add("shutdown"); }, () => { guards++; return new Cleanup(() => guards--); });
            Assert.That(multiplayer.IsNativeOwner, Is.EqualTo(!platformFirst));
            if (!platformFirst) Assert.That(registry.TryAcquire("steam", "480", out peer), Is.True);
            multiplayer.Own(new Cleanup(() => order.Add("connection")));
            multiplayer.Tick(); peer.Pump(UnityEngine.Time.frameCount);
            Assert.That(pumped, Is.EqualTo(1)); Assert.That(initialized, Is.EqualTo(platformFirst ? 0 : 1));
            if (platformFirst) peer.Dispose(); else multiplayer.Dispose();
            Assert.That(multiplayer.UserId, Is.EqualTo(0));
            peer.Dispose(); multiplayer.Dispose();
            Assert.That(stopped, Is.EqualTo(1)); Assert.That(guards, Is.EqualTo(0));
            CollectionAssert.AreEqual(new[] { "connection", "shutdown" }, order);
        }

        /// <summary>Two Editor sessions can acquire the same process marker after a clean shutdown.</summary>
        [Test]
        public void CleanEditorShutdownAllowsAnotherNativeSession()
        {
            if (UnityEngine.Application.platform != UnityEngine.RuntimePlatform.WindowsEditor)
                Assert.Ignore("This verifies Windows Editor marker ownership.");

            string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".attempt");
            try
            {
                int starts = 0, stops = 0;
                using var registry = new Geurts.GameForge.God.ForgeNativeSessionRegistry();
                for (int cycle = 0; cycle < 2; cycle++)
                {
                    using (var multiplayer = Create(registry, () => { starts++; return true; },
                        () => 480, () => 123, () => { }, () => stops++, () => OpenEditorAttempt(path)))
                    {
                        Assert.That(multiplayer.IsNativeOwner, Is.True);
                        Assert.That(File.Exists(path), Is.True);
                        Assert.Throws<IOException>(() => OpenEditorAttempt(path));
                    }
                    Assert.That(File.Exists(path), Is.False);
                }
                Assert.That(starts, Is.EqualTo(2));
                Assert.That(stops, Is.EqualTo(2));
            }
            finally { File.Delete(path); }
        }

        /// <summary>Only a completed native shutdown may retire the Editor's attempt marker.</summary>
        [TestCase(false), TestCase(true)]
        public void FailedStartupOrShutdownKeepsEditorMarker(bool initialized)
        {
            if (UnityEngine.Application.platform != UnityEngine.RuntimePlatform.WindowsEditor)
                Assert.Ignore("This verifies Windows Editor marker ownership.");

            string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".attempt");
            try
            {
                using var registry = new Geurts.GameForge.God.ForgeNativeSessionRegistry();
                Func<IDisposable> guard = () => OpenEditorAttempt(path);
                Action failingShutdown = () => throw new InvalidOperationException("Failed native shutdown.");
                if (initialized)
                {
                    var multiplayer = Create(registry, () => true, () => 480, () => 123, () => { }, failingShutdown, guard);
                    Assert.Throws<AggregateException>(multiplayer.Dispose);
                }
                else
                    Assert.Throws<InvalidOperationException>(() =>
                        Create(registry, () => false, () => 480, () => 123, () => { }, failingShutdown, guard));
                Assert.That(File.Exists(path), Is.True);
                Assert.Throws<IOException>(() => OpenEditorAttempt(path));
            }
            finally { File.Delete(path); }
        }

        /// <summary>Opens a scratch marker with the same sharing rules as the Windows Editor guard.</summary>
        private static FileStream OpenEditorAttempt(string path) =>
            new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read | FileShare.Delete);

        /// <summary>Failed initialization, mismatched app context and missing account release exactly the resources acquired.</summary>
        [TestCase(false, 480U, 123UL, 0), TestCase(true, 481U, 123UL, 1), TestCase(true, 480U, 0UL, 1)]
        public void FailedNativeContextsUnwindWithoutCallingSteam(bool initialized, uint app, ulong account, int expectedStops)
        {
            int guards = 0, stopped = 0;
            using var registry = new Geurts.GameForge.God.ForgeNativeSessionRegistry();
            Assert.Throws<InvalidOperationException>(() => Create(registry, () => initialized, () => app, () => account,
                () => { }, () => stopped++, () => { guards++; return new Cleanup(() => guards--); }));
            Assert.That(stopped, Is.EqualTo(expectedStops)); Assert.That(guards, Is.EqualTo(0));
            Assert.That(registry.TryAcquire("steam", "480", out _), Is.False);
        }
    }
}
