// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.IO;
using FishNet.Managing;
using FishNet.Managing.Object;
using FishNet.Managing.Transporting;
using FishNet.Managing.Timing;
using FishNet.Transporting.Tugboat;
using Geurts.GameForge.Multiplayer.FishNet;
using UnityEditor;
using UnityEngine;

namespace Geurts.GameForge.Multiplayer.Editor
{
    /// <summary>Creates explicit inactive transport templates through Unity serialization APIs without modifying scenes.</summary>
    public static class MultiplayerTemplateBuilder
    {
        /// <summary>Prompts for a new configuration location and creates only missing assets.</summary>
        [MenuItem("Game Forge/Multiplayer/Create Network Configuration")]
        public static void Create()
        {
            string path = EditorUtility.SaveFilePanelInProject("Create Multiplayer Configuration", "DATA_Networking_Multiplayer", "asset", "Choose an empty destination. Existing files are preserved.");
            if (string.IsNullOrEmpty(path)) return;
            CreateCanonicalAt(path);
        }

        /// <summary>Creates new canonical asset names while retaining CreateAt's established filename contract for existing callers.</summary>
        public static MultiplayerNetworkConfiguration CreateCanonicalAt(string path, bool allowMultipleForTests = false)
        {
            string name = Path.GetFileNameWithoutExtension(path);
            if (!System.Text.RegularExpressions.Regex.IsMatch(name ?? "", @"^DATA_[A-Z][A-Za-z0-9]*_[A-Z][A-Za-z0-9]*(?:_(?:0|[1-9][0-9]*))?$"))
                throw new ArgumentException("Name the configuration DATA_Category_Description, with an optional numeric variant.");
            return CreateAssets(path, allowMultipleForTests, true);
        }

        /// <summary>Creates a configuration and its local/Steam manager prefabs at an explicit unused project path.</summary>
        /// <param name="path">An unused .asset path beneath Assets.</param>
        /// <param name="allowMultipleForTests">Permits multiple managers only in explicitly isolated tests.</param>
        /// <returns>The saved configuration, initially in local mode with native Steam disabled.</returns>
        public static MultiplayerNetworkConfiguration CreateAt(string path, bool allowMultipleForTests = false)
        { return CreateAssets(path, allowMultipleForTests, false); }

        /// <summary>Authors only unused destinations, preserving existing references and the caller's selected filename contract.</summary>
        private static MultiplayerNetworkConfiguration CreateAssets(string path, bool allowMultipleForTests, bool canonicalNames)
        {
            string busy = Geurts.GameForge.God.Editor.ForgeEditorOperations.MutationReason(MultiplayerBrick.PackageId);
            if (busy != null) throw new InvalidOperationException(busy);
            if (string.IsNullOrEmpty(path) || !path.StartsWith("Assets/", StringComparison.Ordinal) || !path.EndsWith(".asset", StringComparison.Ordinal) || path.Contains(".."))
                throw new ArgumentException("Select an Assets .asset destination.");
            string prefix = path.Substring(0, path.Length - 6);
            string collectionPath = prefix + "_Prefabs.asset", localPath = prefix + "_Local.prefab", steamPath = prefix + "_Steam.prefab";
            if (canonicalNames)
            {
                var segments = Path.GetFileNameWithoutExtension(path).Split('_');
                string directory = Path.GetDirectoryName(path).Replace('\\', '/') + "/";
                string variant = segments.Length == 4 ? "_" + segments[3] : "";
                string identity = segments[1] + "_" + segments[2];
                collectionPath = directory + "DATA_" + identity + "Prefabs" + variant + ".asset";
                localPath = directory + "CTRL_" + identity + "Local" + variant + ".prefab";
                steamPath = directory + "CTRL_" + identity + "Steam" + variant + ".prefab";
            }
            foreach (string target in new[] { path, collectionPath, localPath, steamPath })
                if (File.Exists(target) || AssetDatabase.LoadMainAssetAtPath(target)) throw new IOException("Preserve the existing asset: " + target);
            if (!Directory.Exists(Path.GetDirectoryName(path))) throw new DirectoryNotFoundException("Create and select the destination folder first.");
            var collection = ScriptableObject.CreateInstance<DefaultPrefabObjects>();
            AssetDatabase.CreateAsset(collection, collectionPath);
            var configuration = ScriptableObject.CreateInstance<MultiplayerNetworkConfiguration>();
            configuration.LocalTemplate = CreateTemplate(localPath, collection, false, allowMultipleForTests, canonicalNames);
            configuration.SteamTemplate = CreateTemplate(steamPath, collection, true, allowMultipleForTests, canonicalNames);
            AssetDatabase.CreateAsset(configuration, path); AssetDatabase.SaveAssets();
            return configuration;
        }

        /// <summary>Authors persistence and transport settings before the manager can run Awake.</summary>
        private static NetworkManager CreateTemplate(string path, DefaultPrefabObjects collection, bool steam, bool multiple, bool canonicalNames)
        {
            var root = new GameObject(canonicalNames ? Path.GetFileNameWithoutExtension(path) : "CTRL_Multiplayer_Network"); root.SetActive(false);
            try
            {
                var transport = steam ? (global::FishNet.Transporting.Transport)root.AddComponent<global::FishySteamworks.FishySteamworks>() : root.AddComponent<Tugboat>();
                if (steam)
                {
                    var settings = new SerializedObject(transport);
                    settings.FindProperty("_peerToPeer").boolValue = true;
                    settings.FindProperty("_maximumClients").intValue = 6;
                    settings.ApplyModifiedPropertiesWithoutUndo();
                }
                var transportManager = root.AddComponent<TransportManager>(); transportManager.Transport = transport;
                var timing = root.AddComponent<TimeManager>();
                var timingSettings = new SerializedObject(timing);
                // Application messages are received/sent every frame; gameplay physics
                // remains owned by Unity and the game's selected fixed-step simulation.
                timingSettings.FindProperty("_timingType").enumValueIndex = 1;
                timingSettings.ApplyModifiedPropertiesWithoutUndo();
                var manager = root.AddComponent<NetworkManager>(); manager.SpawnablePrefabs = collection;
                var serialized = new SerializedObject(manager);
                serialized.FindProperty("_dontDestroyOnLoad").boolValue = false;
                serialized.FindProperty("_persistence").enumValueIndex = multiple ? (int)NetworkManager.PersistenceType.AllowMultiple : (int)NetworkManager.PersistenceType.DestroyNewest;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, path);
                return saved.GetComponent<NetworkManager>();
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }
    }
}
