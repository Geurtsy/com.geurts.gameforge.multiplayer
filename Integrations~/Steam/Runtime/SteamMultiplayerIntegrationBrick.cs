// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using Geurts.GameForge.God;
using UnityEngine.Scripting;

namespace Geurts.GameForge.MultiplayerPrayers.Steam
{
    /// <summary>Optional integration owner whose explicit dependencies close FishySteamworks before either networking or native Steam is stopped.</summary>
    [Brick, Preserve]
    public sealed class SteamMultiplayerIntegrationBrick : IBrick
    {
        public const string PackageId = "com.geurts.gameforge.multiplayerprayers.steam";
        public string Id => PackageId;
        public string DisplayName => "Multiplayer Prayers Steam Integration";
        public string Version => "0.2.0";
        public string[] Dependencies => new[] { BrickHost.GodId, MultiplayerPrayersBrick.PackageId, "com.geurts.gameforge.steam" };
        private IDisposable _lifetime;
        /// <summary>Binds to the already running networking owner without activating Steam or creating any transport.</summary>
        /// <param name="context">God's dependency-ordered integration context.</param>
        public void Start(BrickContext context)
        {
            if (!context.TryGet<MultiplayerSessionService>(out var session)) throw new InvalidOperationException("The multiplayer owner is unavailable.");
            _lifetime = session.BindSteamLifetime(context); context.Own(_lifetime);
        }
        /// <summary>Closes active Steam transport callbacks before God stops the native dependency; repeated stop is safe.</summary>
        public void Stop() { _lifetime?.Dispose(); _lifetime = null; }
    }
}
