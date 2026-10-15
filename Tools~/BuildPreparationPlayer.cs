// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.IO;
using Geurts.GameForge.God;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Profile;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Geurts.GameForge.MultiplayerPrayers.Validation
{
    /// <summary>Explicit create-only scene and Windows Mono builder restricted to this task's isolated fixture.</summary>
    public static class BuildPreparationPlayer
    {
        /// <summary>Builds a stripped Windows preparation probe, without modifying the user's live project or enabling native Steam.</summary>
        public static void Run()
        {
            if (!string.Equals(Path.GetFullPath(Path.Combine(Application.dataPath, "..")), "C:\\Dev\\MPT", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("This private builder accepts only C:/Dev/MPT.");
            const string boot = "Assets/_Project/Scenes/Boot/SCN_BigBang.unity";
            const string content = "Assets/_Project/Scenes/Test/SCN_DevPlayground.unity";
            if (File.Exists(boot) || File.Exists(content)) throw new InvalidOperationException("The private probe scenes already exist; preserve them and inspect before rebuilding.");
            EnsureFolder("Assets/_Project/Scenes/Boot"); EnsureFolder("Assets/_Project/Scenes/Test");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            new GameObject("SYS_Multiplayer_PreparationProbe").AddComponent<PlayerPreparationProbe>();
            new GameObject("SYS_Forge_Bootstrap").AddComponent<ForgeBootstrap>();
            if (!EditorSceneManager.SaveScene(scene, boot)) throw new IOException("Bootstrap scene could not be saved.");
            scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            if (!EditorSceneManager.SaveScene(scene, content)) throw new IOException("Content scene could not be saved.");
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(boot, true), new EditorBuildSettingsScene(content, true) };
            BuildProfile.SetActiveBuildProfile(null);
            if (!EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Standalone, BuildTarget.StandaloneWindows64)) throw new InvalidOperationException("Windows x64 target selection failed.");
            PlayerSettings.companyName = "GeurtsValidation"; PlayerSettings.productName = "MultiplayerPrayersPreparation010";
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
            PlayerSettings.SetApiCompatibilityLevel(NamedBuildTarget.Standalone, ApiCompatibilityLevel.NET_Standard);
            PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.Standalone, ManagedStrippingLevel.High);
            AssetDatabase.SaveAssets();
            const string output = "C:/Dev/MPTE/WinMono/PreparationProbe.exe"; Directory.CreateDirectory(Path.GetDirectoryName(output));
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { boot, content }, locationPathName = output,
                target = BuildTarget.StandaloneWindows64, options = BuildOptions.None });
            File.WriteAllText("C:/Dev/MPTE/WindowsBuild.json", JsonUtility.ToJson(new BuildResultRecord { success = report.summary.result == BuildResult.Succeeded,
                errors = report.summary.totalErrors, warnings = report.summary.totalWarnings, unityVersion = Application.unityVersion,
                backend = "Mono", stripping = "High", activeProfile = "Explicit classic Windows x64 profile; two enabled bootstrap/content scenes" }, true));
            if (report.summary.result != BuildResult.Succeeded) throw new InvalidOperationException("Windows preparation build failed: " + report.summary.result);
        }
        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/'); EnsureFolder(parent);
            string guid = AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
            if (AssetDatabase.GUIDToAssetPath(guid) != path) throw new IOException("A different folder path was created: " + path);
        }
        [Serializable] private sealed class BuildResultRecord { public bool success; public int errors, warnings; public string unityVersion, backend, stripping, activeProfile; }
    }
}
