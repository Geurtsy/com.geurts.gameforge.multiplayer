// IMPORTANT: Follow GeurtsTechnicalTechnique and GeurtsFolderStructureTechnique.
using System;
using System.IO;
using Geurts.GameForge.God;
using Geurts.GameForge.God.Editor;
using Geurts.GameForge.Multiplayer;
using Geurts.GameForge.Multiplayer.Editor;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Native authoring/build entry points copied into an explicitly marked disposable validation project.</summary>
public static class MultiplayerValidation
{
    public const string AssetsRoot = "Assets/_Project";
    public const string Bootstrap = BuildForgeSetup.BootScenePath;
    public const string Playground = AssetsRoot + "/Scenes/Test/SCN_DevPlayground.unity";

    /// <summary>Refuses an unmarked project and requires the explicit silent fixture command line.</summary>
    private static string RequireFixture()
    {
        string root = Path.GetDirectoryName(Application.dataPath);
        if (!File.Exists(Path.Combine(root, ".geurts-multiplayer-fixture")) ||
            Array.IndexOf(Environment.GetCommandLineArgs(), "-geurts-multiplayer-fixture") < 0 ||
            Array.IndexOf(Environment.GetCommandLineArgs(), "-disable-audio") < 0)
            throw new InvalidOperationException("Use an explicitly marked disposable silent fixture, never a consumer project.");
        // CLI executeMethod can precede God's normal Editor delayCall. Initialize that same static host only when absent.
        if (BrickHost.Current == null) BrickHost.Initialize();
        return root;
    }

    /// <summary>Authors folders, inactive templates, protocol and ordinary scenes with native Unity APIs.</summary>
    public static void Prepare()
    {
        RequireFixture();
        foreach (string directory in new[] { AssetsRoot + "/Resources/GeurtsMultiplayer", AssetsRoot + "/Scenes/Boot", AssetsRoot + "/Scenes/Test", AssetsRoot + "/Data/Rendering" })
            Folder(directory);
        string prefix = AssetsRoot + "/Resources/GeurtsMultiplayer/";
        var configuration = AssetDatabase.LoadAssetAtPath<Geurts.GameForge.Multiplayer.FishNet.MultiplayerNetworkConfiguration>(prefix + "DATA_Multiplayer_Qualification.asset");
        if (!configuration) configuration = MultiplayerTemplateBuilder.CreateCanonicalAt(prefix + "DATA_Multiplayer_Qualification.asset", true);
        var protocol = AssetDatabase.LoadAssetAtPath<MultiplayerProtocolDefinition>(prefix + "DATA_Multiplayer_Protocol.asset");
        if (!protocol) protocol = MultiplayerSceneSetup.CreateProtocolAt(prefix + "DATA_Multiplayer_Protocol.asset");
        var serialized = new SerializedObject(protocol);
        var messages = serialized.FindProperty("_messages"); messages.arraySize = 2;
        for (int index = 0; index < 2; index++)
        {
            var entry = messages.GetArrayElementAtIndex(index);
            entry.FindPropertyRelative("Operation").intValue = index + 1;
            entry.FindPropertyRelative("Lane").enumValueIndex = index == 0 ? 0 : 2;
            entry.FindPropertyRelative("MaximumBytes").intValue = index == 0 ? 1024 : 65535;
            entry.FindPropertyRelative("Direction").enumValueIndex = index == 0 ? 0 : 2;
        }
        serialized.ApplyModifiedPropertiesWithoutUndo();
        if (protocol.Validate().Length != 0) throw new InvalidOperationException(protocol.Validate());
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        // Remove only the earlier task-authored fixture location; never run this helper in a consumer project.
        if (AssetDatabase.LoadMainAssetAtPath(AssetsRoot + "/Scenes/Core/SCN_BigBang.unity"))
            AssetDatabase.DeleteAsset(AssetsRoot + "/Scenes/Core/SCN_BigBang.unity");
        var bootstrap = new GameObject("CTRL_Forge_Bootstrap").AddComponent<ForgeBootstrap>();
        var startup = new SerializedObject(bootstrap); startup.FindProperty("_loadOnStart").boolValue = false; startup.ApplyModifiedPropertiesWithoutUndo();
        EditorSceneManager.SaveScene(scene, Bootstrap);
        // Opening a new scene may release asset instances not referenced by that scene. Borrow the current imported instances.
        configuration = AssetDatabase.LoadAssetAtPath<Geurts.GameForge.Multiplayer.FishNet.MultiplayerNetworkConfiguration>(prefix + "DATA_Multiplayer_Qualification.asset");
        protocol = AssetDatabase.LoadAssetAtPath<MultiplayerProtocolDefinition>(prefix + "DATA_Multiplayer_Protocol.asset");
        MultiplayerSceneSetup.AddController(configuration, protocol);
        EditorSceneManager.SaveScene(scene, Bootstrap);
        var content = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var camera = new GameObject("CAM_Qualification_Main").AddComponent<Camera>();
        camera.backgroundColor = new Color(.08f, .1f, .15f); camera.clearFlags = CameraClearFlags.SolidColor;
        camera.transform.position = new Vector3(0, 0, -6);
        var shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (!shader) throw new InvalidOperationException("The selected URP must provide its unlit shader.");
        string materialPath = AssetsRoot + "/Data/Rendering/DATA_Rendering_Qualification.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
        if (!material) { material = new Material(shader); AssetDatabase.CreateAsset(material, materialPath); }
        material.SetColor("_BaseColor", new Color(.1f, .8f, .2f, 1));
        var cube = GameObject.CreatePrimitive(PrimitiveType.Cube); cube.name = "OBJ_Rendering_Qualification";
        cube.GetComponent<MeshRenderer>().sharedMaterial = material;
        EditorSceneManager.SaveScene(content, Playground);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(Bootstrap, true), new EditorBuildSettingsScene(Playground, true) };
        AuthorRenderPipeline();
        PlayerSettings.companyName = "GeurtsForgeQualification"; PlayerSettings.productName = "MultiplayerQualification";
        PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
        EditorSceneManager.OpenScene(Bootstrap, OpenSceneMode.Single);
        AssetDatabase.SaveAssets();
        File.WriteAllText(Path.Combine(RequireFixture(), "fixture-authored.json"), "{\"nativeAssets\":true,\"nativeSteamStarted\":false}");
    }

    /// <summary>Creates the official installed URP asset through its native factory without modifying rendering packages.</summary>
    private static void AuthorRenderPipeline()
    {
        Type type = Type.GetType("UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset, Unity.RenderPipelines.Universal.Runtime", true);
        var factory = type.GetMethod("Create", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
        if (factory == null) throw new InvalidOperationException("The selected official URP must expose its native asset factory.");
        var arguments = factory.GetParameters(); var values = new object[arguments.Length];
        for (int index = 0; index < values.Length; index++) values[index] = arguments[index].HasDefaultValue ? arguments[index].DefaultValue : null;
        var rendererType = Type.GetType("UnityEngine.Rendering.Universal.UniversalRendererData, Unity.RenderPipelines.Universal.Runtime", true);
        var renderer = ScriptableObject.CreateInstance(rendererType);
        AssetDatabase.CreateAsset(renderer, AssetsRoot + "/Data/Rendering/DATA_Rendering_Renderer.asset");
        values[0] = renderer;
        var pipeline = (RenderPipelineAsset)factory.Invoke(null, values);
        AssetDatabase.CreateAsset(pipeline, AssetsRoot + "/Data/Rendering/DATA_Rendering_Qualification.asset");
        GraphicsSettings.defaultRenderPipeline = pipeline; QualitySettings.renderPipeline = pipeline;
    }

    /// <summary>Uses AssetDatabase creation for imported directory metadata.</summary>
    private static void Folder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/'); Folder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }

    /// <summary>Builds only into this fixture's own output and reports actual native build warnings/errors.</summary>
    public static void Build()
    {
        string root = RequireFixture(); Directory.CreateDirectory(Path.Combine(root, "Build"));
        var result = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
            scenes = new[] { Bootstrap, Playground }, target = BuildTarget.StandaloneWindows64,
            locationPathName = Path.Combine(root, "Build/MultiplayerQualification.exe"), options = BuildOptions.Development });
        File.WriteAllText(Path.Combine(root, "build-result.json"), JsonUtility.ToJson(new BuildSummary {
            result = result.summary.result.ToString(), warnings = result.summary.totalWarnings, errors = result.summary.totalErrors }));
        if (result.summary.result != BuildResult.Succeeded || result.summary.totalWarnings != 0 || result.summary.totalErrors != 0)
            throw new InvalidOperationException("The qualification build must succeed without warnings or errors.");
    }

    [Serializable] private sealed class BuildSummary { public string result; public int warnings; public int errors; }
}
