// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using UnityEngine;

namespace Geurts.GameForge.MultiplayerPrayers
{
    /// <summary>Main-thread timeout driver on the God-owned retained network root; never discovers or initializes another owner.</summary>
    public sealed class MultiplayerNetworkDriver : MonoBehaviour
    {
        private MultiplayerSessionService _service;
        internal MultiplayerConfiguration Configuration => _service.Configuration;
        internal void Initialize(MultiplayerSessionService service) { _service = service; }
        private void Update() => _service?.Poll();
        private void OnDestroy() => _service?.Dispose();
    }
}
