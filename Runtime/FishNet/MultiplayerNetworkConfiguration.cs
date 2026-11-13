// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using FishNet.Managing;
using Geurts.GameForge.God;
using Sirenix.OdinInspector;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Geurts.GameForge.Multiplayer.FishNet
{
    /// <summary>Owns authored inactive transport references; God-managed defaults select their runtime use.</summary>
    /// <remarks>Help: create templates through the Multiplayer window. Save mode, port and AppID through this module's God-managed defaults.</remarks>
    [CreateAssetMenu(menuName = "Game Forge/Multiplayer/Network Configuration")]
    public sealed class MultiplayerNetworkConfiguration : ScriptableObject
    {
        [ForgeSection("Templates"), BoxGroup("Templates/References", false), AssetsOnly]
        [Tooltip("Inactive Tugboat manager prefab with automatic persistence disabled.")]
        public NetworkManager LocalTemplate;
        [ForgeSection("Templates"), BoxGroup("Templates/References", false), AssetsOnly]
        [Tooltip("Inactive FishySteamworks manager prefab with P2P enabled and automatic persistence disabled.")]
        public NetworkManager SteamTemplate;

        /// <summary>Instantiates the selected inactive template into the retained bootstrap scene.</summary>
        /// <param name="ownershipScene">The canonical SCN_BigBang scene or the retained owner selected by God's bootstrap contract, including a temporary Editor Play copy.</param>
        /// <param name="settings">Validated God-managed transport defaults for this session.</param>
        /// <param name="maximumPlayers">Maximum supported players for the consuming game.</param>
        /// <returns>The activated, initialized manager owned by the caller.</returns>
        public NetworkManager CreateManager(Scene ownershipScene, MultiplayerSettings settings, int maximumPlayers = 6)
        {
            if (maximumPlayers < 2 || maximumPlayers > 64) throw new ArgumentOutOfRangeException(nameof(maximumPlayers));
            if (settings == null || settings.Validate().Length > 0) throw new InvalidOperationException(settings?.Validate() ?? "God-managed Multiplayer settings are required.");
            NetworkManager template = settings.steamNetworking ? SteamTemplate : LocalTemplate;
            if (!template || template.gameObject.activeSelf || !template.SpawnablePrefabs)
                throw new InvalidOperationException("Configure an inactive Multiplayer manager template and its prefab collection first.");
            // Preserve the canonical scene contract. A renamed Editor Play copy is
            // accepted only when God identifies that exact loaded scene as owner.
            if (!ownershipScene.IsValid() || !ownershipScene.isLoaded ||
                (ownershipScene.name != "SCN_BigBang" && ownershipScene != ForgeBootstrap.RequireOwnershipScene()))
                throw new InvalidOperationException("Multiplayer requires the retained SCN_BigBang ownership scene.");
            NetworkManager manager = Instantiate(template);
            manager.gameObject.name = template.gameObject.name;
            SceneManager.MoveGameObjectToScene(manager.gameObject, ownershipScene);
            manager.gameObject.SetActive(true);
            if (!manager.Initialized) { Destroy(manager.gameObject); throw new InvalidOperationException("Multiplayer manager initialization failed."); }
            manager.TransportManager.Transport.SetMaximumClients(maximumPlayers);
            if (!settings.steamNetworking)
            {
                manager.TransportManager.Transport.SetPort((ushort)settings.localPort);
                manager.TransportManager.Transport.SetServerBindAddress(settings.localServerAddress, global::FishNet.Transporting.IPAddressType.IPv4);
            }
            return manager;
        }
    }
}
