// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using UnityEngine;

namespace Geurts.GameForge.Multiplayer.Cooperative
{
    /// <summary>Main-thread timeout driver on the God-owned retained network root; never discovers or initializes another owner.</summary>
    public sealed class MultiplayerNetworkDriver : MonoBehaviour
    {
        private MultiplayerSessionService _service;
        internal MultiplayerConfiguration Configuration => _service.Configuration;
        /// <summary>Binds this manager driver to its one owning cooperative session.</summary>
        internal void Initialize(MultiplayerSessionService service) { _service = service; }
        /// <summary>Detaches before intentional manager destruction so an old driver cannot dispose a restarted service.</summary>
        internal void Release() { _service = null; }
        /// <summary>Pumps required FishNet/native callbacks and bounded admission timeouts on the main thread.</summary>
        private void Update() => _service?.Poll();
        /// <summary>Disposes an unexpectedly destroyed owner; intentional shutdown detaches first.</summary>
        private void OnDestroy() => _service?.Dispose();
    }
}
