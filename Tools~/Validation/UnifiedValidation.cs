// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.IO;
using System.Linq;
using Geurts.GameForge.Compatibility.Editor;
using Geurts.GameForge.God;
using Geurts.GameForge.God.Editor;
using Geurts.GameForge.Multiplayer;
using Geurts.GameForge.Multiplayer.Cooperative;
using Geurts.GameForge.Multiplayer.Cooperative.Editor;
using Geurts.GameForge.Multiplayer.Cooperative.Validation;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Profile;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Owns isolated unified-package metadata, representative setup and Windows networking validation artifacts.</summary>
public static class UnifiedValidation
{
    /// <summary>Refuses live projects and requires launch-time silence before any setup or player work.</summary>
    private static string RequireFixture()
    {
        string root = Path.GetDirectoryName(Application.dataPath);
        if (!File.Exists(Path.Combine(root, ".geurts-multiplayer-fixture")) || Array.IndexOf(Environment.GetCommandLineArgs(), "-disable-audio") < 0)
            throw new InvalidOperationException("Use a marked disposable silent Multiplayer fixture.");
        return root;
    }
    /// <summary>Uses the actual no-code creators and native serialization to author both profiles without starting networking.</summary>
    public static void Prepare()
    {
        string root = RequireFixture();
        var playerSettings = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset")[0]);
        playerSettings.FindProperty("activeInputHandler").intValue = 1;
        playerSettings.ApplyModifiedPropertiesWithoutUndo();
        MultiplayerValidation.Prepare();
        foreach (bool steam in new[] { false, true })
        {
            string folder = steam ? MultiplayerNetworkSetup.SteamRoot : MultiplayerNetworkSetup.LocalRoot;
            var profile = AssetDatabase.LoadAssetAtPath<MultiplayerNetworkProfile>(folder + "/DATA_Multiplayer_NetworkProfile.asset");
            if (!profile) profile = MultiplayerNetworkSetup.Create(steam);
            var protocol = new SerializedObject(profile.Protocol); var messages = protocol.FindProperty("_messages"); messages.arraySize = 3;
            for (int index = 0; index < 3; index++)
            {
                var entry = messages.GetArrayElementAtIndex(index);
                entry.FindPropertyRelative("Operation").intValue = index + 1;
                entry.FindPropertyRelative("Lane").enumValueIndex = index == 0 ? 0 : index == 1 ? 2 : 1;
                entry.FindPropertyRelative("MaximumBytes").intValue = index == 1 ? 65535 : 1024;
                entry.FindPropertyRelative("Direction").enumValueIndex = 0;
            }
            protocol.ApplyModifiedPropertiesWithoutUndo();
            if (profile.ValidateProfile().Length != 0) throw new InvalidOperationException(profile.ValidateProfile());
        }
        AssetDatabase.SaveAssets();
        File.WriteAllText(Path.Combine(root, "unified-authoring.json"), "{\"localProfile\":true,\"steamProfile\":true,\"nativeSteamStarted\":false,\"creator\":\"MultiplayerNetworkSetup.Create\"}");
    }
    /// <summary>Builds one silent-test Windows development player that can exercise baseline and injected network conditions.</summary>
    public static void Build()
    {
        string root = RequireFixture();
        const string boot = "Assets/_Project/Scenes/Boot/SCN_BigBang.unity", content = "Assets/_Project/Scenes/Test/SCN_DevPlayground.unity";
        var scene = EditorSceneManager.OpenScene(boot, OpenSceneMode.Single);
        GameObject probeRoot = null;
        foreach (var item in scene.GetRootGameObjects()) if (item.GetComponent<PlayerCoopProbe>()) probeRoot = item;
        if (!probeRoot) probeRoot = new GameObject("CTRL_Multiplayer_CooperativeValidation");
        var probe = probeRoot.GetComponent<PlayerCoopProbe>() ?? probeRoot.AddComponent<PlayerCoopProbe>();
        var data = new SerializedObject(probe);
        data.FindProperty("_local").objectReferenceValue = AssetDatabase.LoadAssetAtPath<MultiplayerNetworkProfile>(MultiplayerNetworkSetup.LocalRoot + "/DATA_Multiplayer_NetworkProfile.asset");
        data.FindProperty("_steam").objectReferenceValue = AssetDatabase.LoadAssetAtPath<MultiplayerNetworkProfile>(MultiplayerNetworkSetup.SteamRoot + "/DATA_Multiplayer_NetworkProfile.asset");
        data.ApplyModifiedPropertiesWithoutUndo();
        foreach (var item in scene.GetRootGameObjects())
        {
            if (!item.TryGetComponent<ForgeBootstrap>(out var bootstrap)) continue;
            var settings = new SerializedObject(bootstrap); settings.FindProperty("_loadOnStart").boolValue = true; settings.ApplyModifiedPropertiesWithoutUndo();
        }
        EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(boot, true), new EditorBuildSettingsScene(content, true) };
        BuildProfile.SetActiveBuildProfile(null);
        if (!EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Standalone, BuildTarget.StandaloneWindows64)) throw new InvalidOperationException("Windows target unavailable.");
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
        PlayerSettings.SetApiCompatibilityLevel(NamedBuildTarget.Standalone, ApiCompatibilityLevel.NET_Unity_4_8);
        PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.Standalone, ManagedStrippingLevel.High);
        PlayerSettings.companyName = "GeurtsValidation"; PlayerSettings.productName = "UnifiedMultiplayerValidation";
        string output = Path.Combine(root, "Build/UnifiedCoop.exe"); Directory.CreateDirectory(Path.GetDirectoryName(output));
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { boot, content }, locationPathName = output, target = BuildTarget.StandaloneWindows64, options = BuildOptions.Development });
        File.WriteAllText(Path.Combine(root, "unified-build.json"), JsonUtility.ToJson(new Receipt { success = report.summary.result == BuildResult.Succeeded, errors = report.summary.totalErrors, warnings = report.summary.totalWarnings, unityVersion = Application.unityVersion }, true));
        if (report.summary.result != BuildResult.Succeeded || report.summary.totalErrors != 0 || report.summary.totalWarnings != 0) throw new InvalidOperationException("Windows build must succeed with zero warnings/errors.");
    }
    /// <summary>Uses the owning native Compatibility API and validates the real installed operation declaration in this isolated fixture.</summary>
    public static void PrepareRendering()
    {
        string root = RequireFixture();
        if (!string.Equals(CompatibilityPreflight.PackageVersion, "0.4.2", StringComparison.Ordinal)) throw new InvalidOperationException("Use the exact Compatibility candidate for the Input System Player repair.");
        var api = CompatibilityPreflight.InspectStandaloneApiProfile();
        if (api.RequiresChange) CompatibilityPreflight.ApplyStandaloneApiProfile(true);
        var package = UnityEditor.PackageManager.PackageInfo.GetAllRegisteredPackages().Single(value => value.name == MultiplayerBrick.PackageId);
        var declaration = JsonUtility.FromJson<ForgeCapabilityDeclaration>(File.ReadAllText(Path.Combine(package.resolvedPath, "ForgeCapabilities.json")));
        ForgeProjectReport.ValidateDeclaration(declaration, package.name, package.version);
        var actual = ForgeOperations.Discover(package.name);
        ForgeProjectReport.ValidateDeclaredOperations(declaration, actual);
        if (actual.Count() != declaration.operations.Length) throw new InvalidOperationException("Operation declaration mismatch.");
        var result = CompatibilityPreflight.Prepare("unity_render_pipelines_core_17_6_0_unity66", "C:/gfmp-sdk/original/core", "C:/gf-mpu-core-native");
        if (!result.Succeeded) throw new InvalidOperationException("Native rendering preparation failed.");
        File.WriteAllText(Path.Combine(root, "native-core-preparation.json"), "{\"succeeded\":true,\"compatibilityVersion\":\"0.4.2\",\"actualOperationDeclarationMatched\":true,\"operationCount\":" + actual.Count() + "}");
    }
    /// <summary>Records actual build diagnostics without implying native Steam acceptance.</summary>
    [Serializable] private sealed class Receipt { public bool success; public int errors, warnings; public string unityVersion; }
}
