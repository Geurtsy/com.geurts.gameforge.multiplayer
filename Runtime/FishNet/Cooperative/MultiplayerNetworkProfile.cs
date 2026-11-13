// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using Geurts.GameForge.Multiplayer.FishNet;
using FishNet.Managing;
using FishNet.Object;
using FishNet.Transporting;
using FishNet.Transporting.Tugboat;
using Geurts.GameForge.God;
using Sirenix.OdinInspector;
using UnityEngine;

namespace Geurts.GameForge.Multiplayer.Cooperative
{
    /// <summary>The deliberately selected transport; switching profiles requires releasing the current session owner.</summary>
    public enum COOP_TRANSPORT { LOCAL_TUGBOAT, STEAM_P2P }

    /// <summary>Authored inactive network root and spawnable co-op pawn, validated before any FishNet Awake or socket acquisition.</summary>
    [CreateAssetMenu(menuName = "Geurts Game Forge/Multiplayer/Network Profile", fileName = "DATA_Multiplayer_LocalProfile")]
    public sealed class MultiplayerNetworkProfile : ScriptableObject
    {
        [ForgeSection("Network profile"), BoxGroup("Network profile/Values", false), SerializeField, Tooltip("Selected local or Steam P2P transport. Steam uses the shared Multiplayer native-session owner; the standalone Steam brick remains optional.")]
        private COOP_TRANSPORT _transport = COOP_TRANSPORT.LOCAL_TUGBOAT;
        [ForgeSection("Network profile"), BoxGroup("Network profile/Values", false), Required, SerializeField, Tooltip("Inactive root prefab with one NetworkManager, persistence disabled before Awake, and automatic headless hosting disabled.")]
        private NetworkManager _managerPrefab = null;
        [ForgeSection("Network profile"), BoxGroup("Network profile/Values", false), Required, SerializeField, Tooltip("Predicted plane-movement example registered in the manager's explicit spawnable collection. Replace through a new compatible profile when adding game-specific behavior.")]
        private CoopPredictedPawn _playerPrefab = null;
        [ForgeSection("Network profile"), BoxGroup("Network profile/Values", false), SerializeField, Tooltip("Explicit lower_snake_case gameplay compatibility identity. Change it when game rules or replicated content change.")]
        private string _compatibilityId = "coop_plane_v1";
        [ForgeSection("Network profile"), BoxGroup("Network profile/Values", false), Required, SerializeField, Tooltip("General Multiplayer operation table shared by all peers; cooperative admission gates application messages.")]
        private MultiplayerProtocolDefinition _protocol = null;
        [ForgeSection("Network profile"), BoxGroup("Network profile/Values", false), SerializeField, Tooltip("Matching nonzero wire session identity; not an account credential.")]
        private ulong _sessionIdentity = 1;
        public MultiplayerProtocolDefinition Protocol => _protocol;
        public ulong SessionIdentity => _sessionIdentity;
        public COOP_TRANSPORT Transport => _transport;
        public NetworkManager ManagerPrefab => _managerPrefab;
        public CoopPredictedPawn PlayerPrefab => _playerPrefab;
        public string CompatibilityId => _compatibilityId;

        /// <summary>Checks serialized native ownership and replication prerequisites without creating or activating objects.</summary>
        /// <returns>An actionable issue, or an empty string.</returns>
        public string ValidateProfile()
        {
            if (!_protocol || _protocol.Validate().Length != 0 || _sessionIdentity == 0) return "Assign a valid general Multiplayer protocol and nonzero session identity.";
            if (!Enum.IsDefined(typeof(COOP_TRANSPORT), _transport)) return "Select a supported transport.";
            if (!_managerPrefab || !_playerPrefab) return "Create and assign a network root and predicted pawn using Multiplayer Setup.";
            if (_managerPrefab.gameObject.activeSelf || _managerPrefab.transform.parent) return "The manager prefab must be an inactive root.";
            if (!_managerPrefab.enabled || _managerPrefab.GetComponentsInChildren<NetworkManager>(true).Length != 1) return "Keep exactly one enabled NetworkManager component on the inactive root.";
            if (JsonUtility.FromJson<ManagerPolicy>(JsonUtility.ToJson(_managerPrefab))._dontDestroyOnLoad)
                return "Disable FishNet Dont Destroy On Load on the prefab before activation.";
            var server = _managerPrefab.GetComponent<global::FishNet.Managing.Server.ServerManager>();
            if (!server || server.GetStartOnHeadless()) return "Disable automatic headless hosting on the authored ServerManager.";
            var transport = _managerPrefab.GetComponent<global::FishNet.Managing.Transporting.TransportManager>();
            var transports = _managerPrefab.GetComponentsInChildren<Transport>(true);
            if (!transport || transports.Length != 1 || transport.Transport != transports[0] || transports[0].gameObject != _managerPrefab.gameObject) return "Assign exactly one root transport to TransportManager.";
            if (_transport == COOP_TRANSPORT.LOCAL_TUGBOAT && !(transport.Transport is Tugboat)) return "Local profile requires Tugboat.";
            if (_transport == COOP_TRANSPORT.STEAM_P2P && (transport.Transport.GetType().FullName != "FishySteamworks.FishySteamworks" ||
                !JsonUtility.FromJson<SteamPolicy>(JsonUtility.ToJson(transport.Transport))._peerToPeer)) return "Steam profile requires FishySteamworks with Peer To Peer enabled.";
            if (!_playerPrefab.TryGetComponent<NetworkObject>(out var player) || !player.EnablePrediction || !player.EnableStateForwarding)
                return "Pawn requires NetworkObject prediction and state forwarding.";
            if (!_managerPrefab.SpawnablePrefabs) return "Assign the explicit spawnable prefab collection.";
            bool found = false;
            for (int i = 0; i < _managerPrefab.SpawnablePrefabs.GetObjectCount(); i++)
                if (_managerPrefab.SpawnablePrefabs.GetObject(true, i) == player) found = true;
            if (!found) return "Register the pawn in the explicit spawnable collection.";
            if (string.IsNullOrEmpty(_compatibilityId) || _compatibilityId.Length > 64 || !System.Text.RegularExpressions.Regex.IsMatch(_compatibilityId, "^[a-z0-9]+(?:_[a-z0-9]+)*$"))
                return "Compatibility identity must be lower_snake_case, at most 64 characters.";
            return _playerPrefab.ValidatePawn();
        }

        /// <summary>Hashes declared protocol, timing and example rules for admission; this is compatibility checking, not authentication.</summary>
        /// <param name="configuration">Frozen session timing.</param>
        /// <returns>A stable compatibility fingerprint.</returns>
        public uint Fingerprint(MultiplayerConfiguration configuration)
        {
            string text = _compatibilityId + ":1:" + configuration.simulationTickRate + ":" + configuration.snapshotRate + ":" + _playerPrefab.RuleSignature + ":" + _sessionIdentity + ":" + JsonUtility.ToJson(_protocol);
            uint hash = 2166136261; foreach (char value in text) { hash ^= value; hash *= 16777619; } return hash;
        }
        /// <summary>Reads the serialized pre-Awake persistence policy without activating the prefab.</summary>
        [Serializable] private sealed class ManagerPolicy { public bool _dontDestroyOnLoad = true; }
        /// <summary>Reads the transport's authored peer-routing policy without native initialization.</summary>
        [Serializable] private sealed class SteamPolicy { public bool _peerToPeer = false; }
    }
}
