// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using Unity.Profiling;
using System.IO;
using Geurts.GameForge.God;
using NUnit.Framework;
using UnityEngine;

namespace Geurts.GameForge.Multiplayer.Cooperative.Tests
{
    /// <summary>Behavior checks for preparation, bounded observations, damaged-data preservation and lifecycle withdrawal.</summary>
    public sealed class MultiplayerFoundationTests
    {
        /// <summary>Checks the requested player range and independently budgeted timing defaults.</summary>
        [Test]
        public void CoOpDefaultsAreValidAndReviewOnly()
        {
            var settings = new MultiplayerConfiguration(); Assert.That(settings.ValidateSettings(), Is.Empty);
            var budget = MultiplayerBudget.Evaluate(settings, 4000);
            Assert.That(budget.TickMilliseconds, Is.EqualTo(1000d / 60).Within(.001));
            Assert.That(budget.InterpolationMilliseconds, Is.EqualTo(1000d / 30).Within(.001));
            Assert.That(budget.HostPayloadKilobitsPerSecond, Is.EqualTo(224));
            settings.maximumPlayers = 2; Assert.That(MultiplayerBudget.Evaluate(settings, 4000).HostPayloadKilobitsPerSecond, Is.EqualTo(32));
        }
        /// <summary>Rejects a send cadence that cannot be represented by the initial tick-budget model.</summary>
        /// <param name="rate">Snapshot rate under test.</param>
        [TestCase(0), TestCase(61), TestCase(29)]
        public void InvalidSnapshotCadenceIsRejected(int rate)
        { var settings = new MultiplayerConfiguration { snapshotRate = rate }; Assert.That(settings.ValidateSettings(), Is.Not.Empty); Assert.Throws<ArgumentException>(() => MultiplayerBudget.Evaluate(settings, 1)); }
        /// <summary>Rejects invalid player counts without normalizing authored settings.</summary>
        /// <param name="players">Total player count under test.</param>
        [TestCase(1), TestCase(9)]
        public void PlayerRangeIsExplicit(int players)
        { var settings = new MultiplayerConfiguration { maximumPlayers = players }; Assert.That(settings.ValidateSettings(), Is.Not.Empty); Assert.That(settings.maximumPlayers, Is.EqualTo(players)); }
        /// <summary>Rejects non-finite percentages rather than accepting NaN through range comparisons.</summary>
        [Test]
        public void NonFiniteLossBudgetIsRejected()
        { foreach (float value in new[] { float.NaN, float.PositiveInfinity, -1f, 101f }) Assert.That(new MultiplayerConfiguration { packetLossBudgetPercent = value }.ValidateSettings(), Is.Not.Empty); }
        /// <summary>Marks an over-budget estimate without treating a smaller payload estimate as measured acceptance.</summary>
        [Test]
        public void HostFanOutCanExceedBudget()
        { Assert.That(MultiplayerBudget.Evaluate(new MultiplayerConfiguration(), 100000).PayloadAloneExceedsUploadBudget, Is.True); }
        /// <summary>Rejects invalid payload estimates before arithmetic.</summary>
        [Test]
        public void PayloadEstimatesMustBeFiniteAndNonnegative()
        { foreach (double value in new[] { double.NaN, double.PositiveInfinity, -1d }) Assert.Throws<ArgumentOutOfRangeException>(() => MultiplayerBudget.Evaluate(new MultiplayerConfiguration(), value)); }
        /// <summary>Unknown observations stay unknown, including variation before two actual samples exist.</summary>
        [Test]
        public void NoTelemetryIsUnknown()
        {
            var samples = new LatencyWindow(); Assert.That(samples.Read().HasSamples, Is.False); Assert.That(double.IsNaN(samples.Read().P95Milliseconds), Is.True);
            samples.Record(20); Assert.That(samples.Read().HasVariation, Is.False); Assert.That(double.IsNaN(samples.Read().P95VariationMilliseconds), Is.True);
        }
        /// <summary>Computes nearest-rank percentiles and chronological RTT variation after the ring wraps.</summary>
        [Test]
        public void PercentilesUseOnlyRetainedChronologicalSamples()
        {
            var samples = new LatencyWindow(3); foreach (double value in new[] { 1000d, 10, 20, 30 }) samples.Record(value);
            var snapshot = samples.Read(); Assert.That(snapshot.Count, Is.EqualTo(3)); Assert.That(snapshot.AverageMilliseconds, Is.EqualTo(20));
            Assert.That(snapshot.P95Milliseconds, Is.EqualTo(30)); Assert.That(snapshot.P95VariationMilliseconds, Is.EqualTo(10));
            samples.Clear(); Assert.That(samples.Read().HasSamples, Is.False);
        }
        /// <summary>Refreshes a previously read snapshot on ring overwrite and after clearing the session.</summary>
        [Test]
        public void ReadRefreshesAfterOverwriteAndClear()
        {
            var samples = new LatencyWindow(2);
            samples.Record(10d);
            samples.Record(20d);
            var original = samples.Read();

            samples.Record(50d);
            var overwritten = samples.Read();
            Assert.That(original.AverageMilliseconds, Is.EqualTo(15d));
            Assert.That(overwritten.Count, Is.EqualTo(2));
            Assert.That(overwritten.AverageMilliseconds, Is.EqualTo(35d));
            Assert.That(overwritten.P95Milliseconds, Is.EqualTo(50d));
            Assert.That(overwritten.P95VariationMilliseconds, Is.EqualTo(30d));

            samples.Clear();
            Assert.That(samples.Read().HasSamples, Is.False);
            samples.Record(5d);
            var restarted = samples.Read();
            Assert.That(restarted.Count, Is.EqualTo(1));
            Assert.That(restarted.P95Milliseconds, Is.EqualTo(5d));
            Assert.That(restarted.HasVariation, Is.False);
        }

        /// <summary>Verifies average-only reads agree with the full observation through updates and session reset.</summary>
        [Test]
        public void AverageOnlyReadsTrackSnapshotsThroughRingWrapAndClear()
        {
            var samples = new LatencyWindow(3);
            Assert.That(double.IsNaN(samples.ReadAverageMilliseconds()), Is.True);
            foreach (double reading in new[] { 9.8, 0.1, 19.4, 39.1, 10.3, 599999.9, 0d })
            {
                samples.Record(reading);
                double average = samples.ReadAverageMilliseconds();
                var snapshot = samples.Read();
                Assert.That(average, Is.EqualTo(snapshot.AverageMilliseconds));
                Assert.That(samples.ReadAverageMilliseconds(), Is.EqualTo(average));
            }

            var retained = samples.Read();
            Assert.That(retained.Count, Is.EqualTo(3));
            Assert.That(retained.P95Milliseconds, Is.EqualTo(599999.9));
            Assert.That(retained.P95VariationMilliseconds, Is.EqualTo(599999.9));
            samples.Clear();
            Assert.That(double.IsNaN(samples.ReadAverageMilliseconds()), Is.True);
            samples.Record(2.5);
            Assert.That(samples.Read().AverageMilliseconds, Is.EqualTo(2.5));
            Assert.That(samples.ReadAverageMilliseconds(), Is.EqualTo(2.5));
        }
        /// <summary>Invalid samples leave valid observations intact.</summary>
        [Test]
        public void InvalidSamplesDoNotPolluteTheWindow()
        {
            var samples = new LatencyWindow(); samples.Record(25);
            foreach (double value in new[] { double.NaN, double.NegativeInfinity, -1d }) Assert.Throws<ArgumentOutOfRangeException>(() => samples.Record(value));
            Assert.That(samples.Read().Count, Is.EqualTo(1)); Assert.That(samples.Read().AverageMilliseconds, Is.EqualTo(25));
        }
        /// <summary>Checks the warmed record path with a calibrated Unity allocation marker.</summary>
        [Test]
        public void RecordingUsesBoundedStorageWithoutAllocating()
        {
            var samples = new LatencyWindow(256); samples.Record(1);
            using var recorder = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "GC.Alloc", 1024,
                ProfilerRecorderOptions.CollectOnlyOnCurrentThread);
            GC.KeepAlive(new byte[16384]);
            recorder.Stop();
            Assert.That(recorder.Valid && recorder.Count > 0, Is.True, "Allocation marker positive control");

            recorder.Reset();
            recorder.Start();
            for (int i = 0; i < 10000; i++) samples.Record(i % 250);
            recorder.Stop();

            Assert.That(recorder.Count, Is.Zero);
            Assert.That(samples.Read().Count, Is.EqualTo(256));
        }
        /// <summary>Freezes defaults and invalidates stale caller references when the owner stops.</summary>
        [Test]
        public void ServiceCopiesConfigurationAndStopsIdempotently()
        {
            var configuration = new MultiplayerConfiguration(); var service = new MultiplayerPreparationService(configuration);
            configuration.maximumPlayers = 2; var copy = service.CopyConfiguration(); Assert.That(copy.maximumPlayers, Is.EqualTo(8));
            copy.maximumPlayers = 3; Assert.That(service.CopyConfiguration().maximumPlayers, Is.EqualTo(8));
            service.Dispose(); service.Dispose(); Assert.Throws<ObjectDisposedException>(() => service.Review(1));
        }
        /// <summary>Preserves malformed and newer-schema files through God admission, including when the module is disabled.</summary>
        [Test]
        public void UnsupportedSavedDataIsRetained()
        {
            string root = Path.Combine(Path.GetTempPath(), "MPS_" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(root);
            try
            {
                var store = new BrickSettingsStore(root); store.RegisterValidation(MultiplayerBrick.PackageId, new MultiplayerBrick().ValidateSettingsJson);
                string path = Path.Combine(root, MultiplayerBrick.PackageId + ".json");
                foreach (string text in new[] { "{broken", JsonUtility.ToJson(new BrickSettingsRecord { id = MultiplayerBrick.PackageId, enabled = false, json = "{\"cooperative\":{\"schemaVersion\":2}}" }) })
                {
                    File.WriteAllText(path, text);
                    Assert.Throws<InvalidDataException>(() => store.Load<MultiplayerSettings>(MultiplayerBrick.PackageId));
                    Assert.Throws<InvalidDataException>(() => store.Save(MultiplayerBrick.PackageId, new MultiplayerSettings()));
                    Assert.That(File.ReadAllText(path), Is.EqualTo(text));
                }
            }
            finally { if (File.Exists(Path.Combine(root, MultiplayerBrick.PackageId + ".json"))) File.Delete(Path.Combine(root, MultiplayerBrick.PackageId + ".json")); Directory.Delete(root); }
        }
        /// <summary>God starts the preparation brick once, withdraws it on disable and starts a fresh service on re-enable.</summary>
        [Test]
        public void GodOwnsStartDisableRestartAndWithdrawal()
        {
            string root = Path.Combine(Path.GetTempPath(), "MPL_" + Guid.NewGuid().ToString("N"));
            using (var registry = new BrickRegistry(new BrickSettingsStore(root)))
            {
                registry.Register(new Foundation()); registry.Register(new MultiplayerBrick());
                Assert.That(registry.TryGet<MultiplayerPreparationService>(out var first), Is.True);
                Assert.That(Directory.Exists(root), Is.False, "Startup must not create settings or session storage.");
                registry.SetEnabled(MultiplayerBrick.PackageId, false);
                Assert.That(registry.TryGet<MultiplayerPreparationService>(out _), Is.False); Assert.Throws<ObjectDisposedException>(() => first.Review(1));
                registry.SetEnabled(MultiplayerBrick.PackageId, true);
                Assert.That(registry.TryGet<MultiplayerPreparationService>(out var second), Is.True); Assert.That(second, Is.Not.SameAs(first));
            }
            string path = Path.Combine(root, MultiplayerBrick.PackageId + ".json"); if (File.Exists(path)) File.Delete(path); if (Directory.Exists(root)) Directory.Delete(root);
        }
    /// <summary>Provides the minimal God identity for focused lifecycle checks.</summary>
        private sealed class Foundation : IBrick
        {
            public string Id => BrickHost.GodId; public string DisplayName => "God lifecycle fixture"; public string Version => "0.39.3"; public string[] Dependencies => Array.Empty<string>();
            /// <summary>Supplies only the God identity needed for isolated lifecycle tests.</summary>
            /// <param name="context">Fixture-owned context.</param>
            public void Start(BrickContext context) { }
            /// <summary>Releases the fixture's empty foundation lifetime.</summary>
            public void Stop() { }
        }
    }
}
