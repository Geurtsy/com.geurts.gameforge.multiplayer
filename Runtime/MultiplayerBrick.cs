// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using Geurts.GameForge.God;
using UnityEngine.Scripting;

namespace Geurts.GameForge.Multiplayer
{
    /// <summary>Registers the transport-neutral multiplayer service with Geurts Game Forge God.</summary>
    [Brick]
    [Preserve]
    public sealed class MultiplayerBrick : IBrick, IBrickSettingsValidation
    {
        public const string PackageId = "com.geurts.gameforge.multiplayer";
        private MultiplayerService _service;
        private Cooperative.MultiplayerPreparationService _preparation;

        /// <summary>Gets the stable multiplayer brick identity.</summary>
        public string Id => PackageId;

        /// <summary>Validates this owner's saved payload without activating any transport.</summary>
        public void ValidateSettingsJson(string json) => BrickSettingsStore.ValidateJson<MultiplayerSettings>(json);

        /// <summary>Gets the human-readable multiplayer brick name.</summary>
        public string DisplayName => "Geurts Game Forge Multiplayer";

        /// <summary>Gets the package version supplied by this implementation.</summary>
        public string Version => "0.6.3";

        /// <summary>Gets the mandatory Geurts Game Forge God dependency.</summary>
        public string[] Dependencies => new[] { BrickHost.GodId };

        /// <summary>Creates the scoped multiplayer capability and binds it to registered project backends.</summary>
        /// <param name="context">The God-owned lifetime and capability context.</param>
        public void Start(BrickContext context)
        {
            _service = new MultiplayerService(context.Settings.Load<MultiplayerSettings>(Id));
            try
            {
                context.Provide<IGameForgeMultiplayerService>(_service);
                _preparation = new Cooperative.MultiplayerPreparationService(_service.Configuration.cooperative);
                context.Own(_preparation); context.Provide(_preparation);
            }
            catch
            {
                _service.Dispose();
                _service = null;
                throw;
            }
        }

        /// <summary>Stops the service and releases all backend subscriptions.</summary>
        public void Stop()
        {
            _preparation?.Dispose(); _preparation = null;
            MultiplayerService service = _service;
            _service = null;
            if (service != null) service.Dispose();
        }
    }
}
