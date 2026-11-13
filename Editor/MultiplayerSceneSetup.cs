// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.IO;
using Geurts.GameForge.God.Editor;
using Geurts.GameForge.Multiplayer.FishNet;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Geurts.GameForge.Multiplayer.Editor
{
    /// <summary>Creates explicitly selected protocol assets and bootstrap controllers without replacing scenes or authored objects.</summary>
    public static class MultiplayerSceneSetup
    {
        /// <summary>Creates one new protocol asset in an existing Assets directory, preserving conflicting content.</summary>
        public static MultiplayerProtocolDefinition CreateProtocolAt(string path)
        {
            string busy = ForgeEditorOperations.MutationReason(MultiplayerBrick.PackageId);
            if (busy != null) throw new InvalidOperationException(busy);
            if (string.IsNullOrEmpty(path) || !path.StartsWith("Assets/", StringComparison.Ordinal) || !path.EndsWith(".asset", StringComparison.Ordinal) || path.Contains(".."))
                throw new ArgumentException("Choose a new .asset path beneath Assets.", nameof(path));
            if (File.Exists(path) || AssetDatabase.LoadMainAssetAtPath(path)) throw new IOException("Preserve the existing asset: " + path);
            if (!Directory.Exists(Path.GetDirectoryName(path))) throw new DirectoryNotFoundException("Create the destination folder first.");
            var protocol = ScriptableObject.CreateInstance<MultiplayerProtocolDefinition>();
            AssetDatabase.CreateAsset(protocol, path); AssetDatabase.SaveAssets(); return protocol;
        }

        /// <summary>Adds one configured controller to the loaded canonical bootstrap, recording Undo without saving the scene.</summary>
        public static MultiplayerSessionController AddController(MultiplayerNetworkConfiguration configuration, MultiplayerProtocolDefinition protocol)
        {
            string busy = ForgeEditorOperations.MutationReason(MultiplayerBrick.PackageId);
            if (busy != null) throw new InvalidOperationException(busy);
            if (!configuration || !protocol) throw new InvalidOperationException("Select a network configuration and protocol first.");
            var scene = SceneManager.GetSceneByName("SCN_BigBang");
            if (!scene.IsValid() || !scene.isLoaded) throw new InvalidOperationException("Open the existing SCN_BigBang additively first.");
            foreach (var root in scene.GetRootGameObjects())
                if (root.GetComponentInChildren<MultiplayerSessionController>(true)) throw new InvalidOperationException("Preserve the existing bootstrap session controller.");
            var owner = new GameObject("CTRL_Multiplayer_Session");
            SceneManager.MoveGameObjectToScene(owner, scene); Undo.RegisterCreatedObjectUndo(owner, "Add Multiplayer session controller");
            var controller = Undo.AddComponent<MultiplayerSessionController>(owner); controller.Configure(configuration, protocol);
            EditorUtility.SetDirty(controller); EditorSceneManager.MarkSceneDirty(scene); Selection.activeGameObject = owner; return controller;
        }
    }
}
