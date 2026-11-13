// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using Geurts.GameForge.Multiplayer.Editor;
using System.IO;
using System.Linq;
using FishNet.Component.Observing;
using FishNet.Managing;
using FishNet.Managing.Object;
using FishNet.Managing.Observing;
using FishNet.Managing.Predicting;
using FishNet.Managing.Server;
using FishNet.Managing.Statistic;
using FishNet.Managing.Timing;
using FishNet.Managing.Transporting;
using FishNet.Object;
using FishNet.Observing;
using FishNet.Transporting;
using FishNet.Transporting.Tugboat;
using Geurts.GameForge.God.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Geurts.GameForge.Multiplayer.Cooperative.Editor
{
    /// <summary>Explicit create-only setup using Unity serialization before any NetworkManager activation; existing assets and scenes are preserved.</summary>
    public static class MultiplayerNetworkSetup
    {
        public const string LocalRoot = "Assets/_Generated/Multiplayer/Cooperative/Local";
        public const string SteamRoot = "Assets/_Generated/Multiplayer/Cooperative/Steam";
        /// <summary>Creates an inactive root, predicted pawn, Input System bindings and profile in a new generated folder.</summary>
        /// <param name="steam">Whether to use the already installed FishySteamworks type, without initializing Steam.</param>
        /// <returns>The saved and validated new profile.</returns>
        public static MultiplayerNetworkProfile Create(bool steam)
        {
            string reason = ForgeEditorOperations.MutationReason(MultiplayerBrick.PackageId);
            if (reason != null) throw new InvalidOperationException(reason);
            string root = steam ? SteamRoot : LocalRoot;
            if (AssetDatabase.IsValidFolder(root) || Directory.Exists(root)) throw new IOException("Setup folder already exists; inspect and reuse it. Nothing was replaced: " + root);
            Type transportType = steam ? TypeCache.GetTypesDerivedFrom<Transport>().FirstOrDefault(type => type.FullName == "FishySteamworks.FishySteamworks") : typeof(Tugboat);
            if (transportType == null) throw new InvalidOperationException("Install the unmodified FishySteamworks transport source and Steamworks.NET first. See SteamIntegration.md. Do not import its example SteamManager.");
            var configuration = MultiplayerPreparation.Load().cooperative;
            EnsureFolder(root);
            GameObject pawnRoot = null, managerRoot = null, controlsRoot = null;
            try
            {
                var actions = ScriptableObject.CreateInstance<InputActionAsset>();
                var map = new InputActionMap("coop"); var move = map.AddAction("move", InputActionType.Value); move.expectedControlType = "Vector2";
                move.AddCompositeBinding("2DVector").With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s").With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
                move.AddBinding("<Gamepad>/leftStick"); actions.AddActionMap(map);
                AssetDatabase.CreateAsset(actions, root + "/DATA_Multiplayer_MoveActions.asset");
                var actionReference = InputActionReference.Create(move); AssetDatabase.AddObjectToAsset(actionReference, actions);
                pawnRoot = new GameObject("OBJ_Multiplayer_CoopPawn"); pawnRoot.SetActive(false);
                var networkObject = pawnRoot.AddComponent<NetworkObject>();
                var pawn = pawnRoot.AddComponent<CoopPredictedPawn>(); Set(pawn, "_moveAction", actionReference);
                var visual = GameObject.CreatePrimitive(PrimitiveType.Capsule); visual.name = "ENV_Multiplayer_PawnVisual";
                visual.transform.SetParent(pawnRoot.transform, false); visual.transform.localPosition = Vector3.up;
                UnityEngine.Object.DestroyImmediate(visual.GetComponent<Collider>());
                var serializedPawn = new SerializedObject(networkObject);
                serializedPawn.FindProperty("_enablePrediction").boolValue = true;
                serializedPawn.FindProperty("_enableStateForwarding").boolValue = true;
                serializedPawn.FindProperty("_graphicalObject").objectReferenceValue = visual.transform;
                serializedPawn.FindProperty("_ownerInterpolation").intValue = 1;
                serializedPawn.FindProperty("_spectatorInterpolation").intValue = Math.Max(1, configuration.interpolationSnapshots * configuration.simulationTickRate / configuration.snapshotRate);
                serializedPawn.FindProperty("_adaptiveInterpolation").enumValueIndex = 0;
                serializedPawn.FindProperty("_ownerSmoothedProperties").intValue = 1;
                serializedPawn.FindProperty("_spectatorSmoothedProperties").intValue = 1;
                serializedPawn.ApplyModifiedPropertiesWithoutUndo();
                var sceneCondition = ScriptableObject.CreateInstance<SceneCondition>(); AssetDatabase.CreateAsset(sceneCondition, root + "/DATA_Multiplayer_SceneCondition.asset");
                var observer = pawnRoot.AddComponent<NetworkObserver>(); var serializedObserver = new SerializedObject(observer);
                serializedObserver.FindProperty("_observerConditions").arraySize = 1;
                serializedObserver.FindProperty("_observerConditions").GetArrayElementAtIndex(0).objectReferenceValue = sceneCondition;
                serializedObserver.ApplyModifiedPropertiesWithoutUndo();
                pawnRoot.SetActive(true);
                var pawnAsset = PrefabUtility.SaveAsPrefabAsset(pawnRoot, root + "/OBJ_Multiplayer_CoopPawn.prefab");
                var prefabs = ScriptableObject.CreateInstance<SinglePrefabObjects>(); prefabs.AddObject(pawnAsset.GetComponent<NetworkObject>(), false, false);
                AssetDatabase.CreateAsset(prefabs, root + "/DATA_Multiplayer_SpawnablePrefabs.asset");
                managerRoot = new GameObject("CTRL_Multiplayer_NetworkHost"); managerRoot.SetActive(false);
                var transport = (Transport)managerRoot.AddComponent(transportType);
                if (steam) { var serializedTransport = new SerializedObject(transport); serializedTransport.FindProperty("_peerToPeer").boolValue = true; serializedTransport.ApplyModifiedPropertiesWithoutUndo(); }
                var transportManager = managerRoot.AddComponent<TransportManager>(); transportManager.Transport = transport;
                var server = managerRoot.AddComponent<ServerManager>(); server.SetStartOnHeadless(false);
                var time = managerRoot.AddComponent<TimeManager>(); time.SetTickRate((ushort)configuration.simulationTickRate);
                var prediction = managerRoot.AddComponent<PredictionManager>(); prediction.SetMaximumServerReplicates(3);
                // Preserve the vendor's bounded redundant history; two states trade one tick of buffering for loss recovery.
                var manager = managerRoot.AddComponent<NetworkManager>(); manager.SpawnablePrefabs = prefabs;
                var serializedManager = new SerializedObject(manager); serializedManager.FindProperty("_dontDestroyOnLoad").boolValue = false;
                serializedManager.FindProperty("_refreshDefaultPrefabs").boolValue = false; serializedManager.ApplyModifiedPropertiesWithoutUndo();
                var managerAsset = PrefabUtility.SaveAsPrefabAsset(managerRoot, root + "/CTRL_Multiplayer_NetworkHost.prefab");
                var protocol = MultiplayerSceneSetup.CreateProtocolAt(root + "/DATA_Multiplayer_Protocol.asset");
                var profile = ScriptableObject.CreateInstance<MultiplayerNetworkProfile>();
                Set(profile, "_protocol", protocol);
                Set(profile, "_transport", steam ? 1 : 0); Set(profile, "_managerPrefab", managerAsset.GetComponent<NetworkManager>()); Set(profile, "_playerPrefab", pawnAsset.GetComponent<CoopPredictedPawn>());
                AssetDatabase.CreateAsset(profile, root + "/DATA_Multiplayer_NetworkProfile.asset");
                controlsRoot = new GameObject("UI_Multiplayer_SessionControls");
                var controls = controlsRoot.AddComponent<MultiplayerSessionControls>(); Set(controls, "_profile", profile);
                var panelSettings = ScriptableObject.CreateInstance<PanelSettings>(); panelSettings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
                panelSettings.referenceResolution = new Vector2Int(1280, 720); AssetDatabase.CreateAsset(panelSettings, root + "/PANEL_Multiplayer_Session.asset");
                string themePath = root + "/TSS_Multiplayer_Session.tss";
                File.WriteAllText(themePath, "@import url(\"unity-theme://default\");\r\n"); AssetDatabase.ImportAsset(themePath, ImportAssetOptions.ForceSynchronousImport);
                panelSettings.themeStyleSheet = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(themePath); EditorUtility.SetDirty(panelSettings);
                controlsRoot.AddComponent<UIDocument>().panelSettings = panelSettings;
                controlsRoot.AddComponent<MultiplayerSessionPanel>();
                PrefabUtility.SaveAsPrefabAsset(controlsRoot, root + "/UI_Multiplayer_SessionControls.prefab");
                AssetDatabase.SaveAssets();
                string issue = profile.ValidateProfile(); if (issue.Length != 0) throw new InvalidOperationException("Generated profile needs correction: " + issue);
                Selection.activeObject = profile; return profile;
            }
            finally
            {
                if (pawnRoot) UnityEngine.Object.DestroyImmediate(pawnRoot);
                if (managerRoot) UnityEngine.Object.DestroyImmediate(managerRoot);
                if (controlsRoot) UnityEngine.Object.DestroyImmediate(controlsRoot);
            }
        }
        /// <summary>Assigns a typed Unity reference through the native serialized-property owner.</summary>
        internal static void Set(UnityEngine.Object target, string field, UnityEngine.Object value)
        { var data = new SerializedObject(target); data.FindProperty(field).objectReferenceValue = value; data.ApplyModifiedPropertiesWithoutUndo(); }
        /// <summary>Assigns a numeric authoring field before creating a new asset.</summary>
        internal static void Set(UnityEngine.Object target, string field, int value)
        { var data = new SerializedObject(target); data.FindProperty(field).intValue = value; data.ApplyModifiedPropertiesWithoutUndo(); }
        /// <summary>Creates only missing authoring folders through AssetDatabase without replacing content.</summary>
        private static void EnsureFolder(string path)
        { if (AssetDatabase.IsValidFolder(path)) return; string parent = Path.GetDirectoryName(path).Replace('\\', '/'); EnsureFolder(parent); AssetDatabase.CreateFolder(parent, Path.GetFileName(path)); }
    }
}
