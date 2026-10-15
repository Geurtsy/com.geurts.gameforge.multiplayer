// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.IO;
using Geurts.GameForge.God;
using NUnit.Framework;

namespace Geurts.GameForge.MultiplayerPrayers.Steam.Tests
{
    /// <summary>Exercises real God dependency ordering without initializing Steam or creating transport objects.</summary>
    public sealed class SteamLifetimeTests
    {
        /// <summary>Closes the integration lease before native-owner Stop, and rebinds only after dependency restoration.</summary>
        [Test]
        public void NativeOwnerStopsAfterTransportLeaseAndDependencyRestartRebinds()
        {
            string root = Path.Combine(Path.GetTempPath(), "MPSteam_" + Guid.NewGuid().ToString("N"));
            using (var registry = new BrickRegistry(new BrickSettingsStore(root)))
            {
                registry.Register(new Foundation()); registry.Register(new MultiplayerPrayersBrick());
                Assert.That(registry.TryGet<MultiplayerSessionService>(out var session), Is.True);
                var steam = new NativeOwner(); registry.Register(steam); registry.Register(new SteamMultiplayerIntegrationBrick());
                Assert.That(session.SteamLifetimeBound, Is.True);
                registry.Unregister(steam.Id);
                Assert.That(steam.SawTransportLeaseClosed, Is.True); Assert.That(session.SteamLifetimeBound, Is.False);
                var restarted = new NativeOwner(); registry.Register(restarted); Assert.That(session.SteamLifetimeBound, Is.True);
                registry.Unregister(MultiplayerPrayersBrick.PackageId);
                Assert.That(session.SteamLifetimeBound, Is.False); Assert.That(session.State, Is.EqualTo(COOP_SESSION_STATE.DISPOSED));
            }
            Assert.That(Directory.Exists(root), Is.False, "Lifecycle-only cooperation must create no settings or native session storage.");
        }
        private sealed class NativeOwner : IBrick
        {
            private MultiplayerSessionService _session;
            public bool SawTransportLeaseClosed { get; private set; }
            public string Id => "com.geurts.gameforge.steam";
            public string DisplayName => "Native lifetime fixture";
            public string Version => "0.3.0";
            public string[] Dependencies => new[] { BrickHost.GodId };
            /// <summary>Captures the existing core service; no native provider is acquired.</summary><param name="context">Fixture context.</param>
            public void Start(BrickContext context) { context.TryGet(out _session); }
            /// <summary>Observes that dependents released their transport lease before native shutdown.</summary>
            public void Stop() { SawTransportLeaseClosed = !_session.SteamLifetimeBound; }
        }
        private sealed class Foundation : IBrick
        {
            public string Id => BrickHost.GodId;
            public string DisplayName => "God lifecycle fixture";
            public string Version => "0.39.3";
            public string[] Dependencies => Array.Empty<string>();
            /// <summary>Supplies the existing God identity to the isolated registry.</summary><param name="context">Fixture context.</param>
            public void Start(BrickContext context) { }
            /// <summary>Releases the empty fixture lifetime.</summary>
            public void Stop() { }
        }
    }
}
