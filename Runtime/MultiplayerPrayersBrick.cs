// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using Geurts.GameForge.God;
using UnityEngine.Scripting;

namespace Geurts.GameForge.MultiplayerPrayers
{
    /// <summary>Registers offline multiplayer preparation under God's sole lifecycle, without sockets, scene objects or Steam activation.</summary>
    [Brick, Preserve]
    public sealed class MultiplayerPrayersBrick : IBrick, IBrickSettingsValidation
    {
        public const string PackageId = "com.geurts.gameforge.multiplayerprayers";
        public const string PackageVersion = "0.1.0";
        public string Id => PackageId;
        public string DisplayName => "Geurts Game Forge Multiplayer Prayers";
        public string Version => PackageVersion;
        public string[] Dependencies => new[] { BrickHost.GodId };
        private MultiplayerPreparationService _service;

        /// <summary>Rejects unsupported saved fields or values without modifying the owning settings file.</summary>
        /// <param name="json">The complete settings payload inside God's per-brick envelope.</param>
        public void ValidateSettingsJson(string json) => BrickSettingsStore.ValidateJson<MultiplayerConfiguration>(json);

        /// <summary>Loads validated defaults and publishes one preparation service; starting never opens a connection or writes settings.</summary>
        /// <param name="context">God's capability, settings and disposal owner.</param>
        public void Start(BrickContext context)
        {
            if (context == null) throw new ArgumentNullException(nameof(context));
            if (_service != null) throw new InvalidOperationException("Multiplayer Prayers is already started.");
            _service = new MultiplayerPreparationService(context.Settings.Load<MultiplayerConfiguration>(PackageId));
            context.Own(_service); context.Provide(_service);
        }

        /// <summary>Invalidates the owned service; repeated calls and partial startup remain safe.</summary>
        public void Stop() { _service?.Dispose(); _service = null; }
    }
}
