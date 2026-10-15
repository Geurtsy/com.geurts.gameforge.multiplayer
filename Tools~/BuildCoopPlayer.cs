// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.IO;
using Geurts.GameForge.God;
using Geurts.GameForge.MultiplayerPrayers.Editor;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Profile;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Geurts.GameForge.MultiplayerPrayers.Validation
{
    /// <summary>Private isolated fixture builder; produces local client-host probes and a compiled but native-off Steam profile.</summary>
    public static class BuildCoopPlayer
    {
        /// <summary>Creates missing probe-owned scenes, validates generated profiles, and builds Windows x64 Mono High without opening the user's project.</summary>
        public static void Run()
        {
            string project = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            if (project != "C:\\Dev\\MP2" && project != "C:\\Dev\\MP2N") throw new InvalidOperationException("Private builder only accepts C:/Dev/MP2 and MP2N.");
            const string boot = "Assets/_Project/Scenes/Boot/SCN_BigBang.unity", content = "Assets/_Project/Scenes/Test/SCN_DevPlayground.unity";
            var local = Profile(false); var steam = Profile(true);
            if (!File.Exists(boot))
            {
                Folder("Assets/_Project/Scenes/Boot"); Folder("Assets/_Project/Scenes/Test");
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                new GameObject("CTRL_Forge_Bootstrap").AddComponent<ForgeBootstrap>();
                var probe = new GameObject("CTRL_Multiplayer_AcceptanceProbe").AddComponent<PlayerCoopProbe>();
                var data = new SerializedObject(probe); data.FindProperty("_local").objectReferenceValue = local; data.FindProperty("_steam").objectReferenceValue = steam; data.ApplyModifiedPropertiesWithoutUndo();
                if (!EditorSceneManager.SaveScene(scene, boot)) throw new IOException("Bootstrap save failed.");
                scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                if (!EditorSceneManager.SaveScene(scene, content)) throw new IOException("Content save failed.");
            }
            // NewScene(Single) may unload assets which were only retained by an Editor local variable.
            // Reacquire persistent profile references after opening the actual owned bootstrap.
            var bootstrap = EditorSceneManager.OpenScene(boot, OpenSceneMode.Single);
            foreach (var root in bootstrap.GetRootGameObjects())
            {
                if (!root.TryGetComponent<PlayerCoopProbe>(out var probe)) continue;
                var data = new SerializedObject(probe);
                data.FindProperty("_local").objectReferenceValue = AssetDatabase.LoadAssetAtPath<MultiplayerNetworkProfile>(MultiplayerNetworkSetup.LocalRoot + "/DATA_Multiplayer_NetworkProfile.asset");
                data.FindProperty("_steam").objectReferenceValue = AssetDatabase.LoadAssetAtPath<MultiplayerNetworkProfile>(MultiplayerNetworkSetup.SteamRoot + "/DATA_Multiplayer_NetworkProfile.asset");
                if (!data.FindProperty("_local").objectReferenceValue || !data.FindProperty("_steam").objectReferenceValue) throw new InvalidOperationException("Persistent profile reference admission failed.");
                data.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.SetDirty(probe);
            }
            EditorSceneManager.MarkSceneDirty(bootstrap); if (!EditorSceneManager.SaveScene(bootstrap)) throw new IOException("Probe reference save failed.");
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(boot, true), new EditorBuildSettingsScene(content, true) };
            BuildProfile.SetActiveBuildProfile(null);
            if (!EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Standalone, BuildTarget.StandaloneWindows64)) throw new InvalidOperationException("Windows target failed.");
            PlayerSettings.companyName = "GeurtsValidation"; PlayerSettings.productName = "MultiplayerPrayersCoop020Network";
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
            PlayerSettings.SetApiCompatibilityLevel(NamedBuildTarget.Standalone, ApiCompatibilityLevel.NET_Standard);
            PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.Standalone, ManagedStrippingLevel.High);
            var settings = new BrickSettingsStore(project + "/ProjectSettings/GeurtsGameForge");
            settings.RegisterValidation(Geurts.GameForge.Steam.SteamBrick.PackageId, new Geurts.GameForge.Steam.SteamBrick().ValidateSettingsJson);
            settings.Save(Geurts.GameForge.Steam.SteamBrick.PackageId, new Geurts.GameForge.Steam.SteamConfiguration { windowsBackend = "Mono" });
            AssetDatabase.SaveAssets();
            bool development = Array.IndexOf(Environment.GetCommandLineArgs(), "--coop-development") >= 0;
            string evidence = project + "E"; string output = evidence + (development ? "/WinDev/CoopProbe.exe" : "/WinMono/CoopProbe.exe"); Directory.CreateDirectory(Path.GetDirectoryName(output));
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { boot, content }, locationPathName = output,
                target = BuildTarget.StandaloneWindows64, options = development ? BuildOptions.Development : BuildOptions.None });
            File.WriteAllText(evidence + (development ? "/WindowsDevelopmentBuild.json" : "/WindowsBuild.json"), JsonUtility.ToJson(new BuildReceipt { success = report.summary.result == BuildResult.Succeeded, development = development,
                errors = report.summary.totalErrors, warnings = report.summary.totalWarnings, unityVersion = Application.unityVersion, backend = "Mono", stripping = "High",
                candidate = Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText(project + "/Packages/packages-lock.json"))["dependencies"]["com.geurts.gameforge.multiplayerprayers"]["hash"].ToString() }, true));
            if (report.summary.result != BuildResult.Succeeded) throw new InvalidOperationException("Co-op build failed: " + report.summary.result);
        }
        private static MultiplayerNetworkProfile Profile(bool steam)
        {
            string path = (steam ? MultiplayerNetworkSetup.SteamRoot : MultiplayerNetworkSetup.LocalRoot) + "/DATA_Multiplayer_NetworkProfile.asset";
            var profile = AssetDatabase.LoadAssetAtPath<MultiplayerNetworkProfile>(path) ?? MultiplayerNetworkSetup.Create(steam);
            string issue = profile.ValidateProfile(); if (issue.Length != 0) throw new InvalidOperationException(issue); return profile;
        }
        private static void Folder(string path)
        { if (AssetDatabase.IsValidFolder(path)) return; string parent = Path.GetDirectoryName(path).Replace('\\', '/'); Folder(parent); AssetDatabase.CreateFolder(parent, Path.GetFileName(path)); }
        [Serializable] private sealed class BuildReceipt { public bool success, development; public int errors, warnings; public string unityVersion, backend, stripping, candidate; }
    }
}
