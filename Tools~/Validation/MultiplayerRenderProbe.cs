// IMPORTANT: Follow GeurtsTechnicalTechnique and GeurtsFolderStructureTechnique. Disposable fixture only.
using System;
using System.Collections;
using System.IO;
using System.Linq;
using Geurts.GameForge.God;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>Checks the selected URP asset and active fixture camera in an explicitly requested silent standalone process.</summary>
public sealed class MultiplayerRenderProbe : MonoBehaviour
{
    /// <summary>Creates a temporary probe from the opt-in fixture command line.</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void StartExplicitProbe()
    {
        var args = Environment.GetCommandLineArgs();
        if (Application.isEditor || Array.IndexOf(args, "-geurts-render-fixture") < 0 || Array.IndexOf(args, "-disable-audio") < 0) return;
        var root = ForgeBootstrap.CreateRuntimeHost("DBG_Multiplayer_RenderingQualification");
        root.AddComponent<MultiplayerRenderProbe>();
    }

    /// <summary>Loads the fixture scene and reports its camera and selected render-pipeline configuration.</summary>
    /// <returns>The coroutine waiting for the additive fixture scene.</returns>
    private IEnumerator Start()
    {
        var args = Environment.GetCommandLineArgs();
        int index = Array.IndexOf(args, "-geurts-render-output");
        if (index < 0 || index + 1 >= args.Length || !Path.IsPathFullyQualified(args[index + 1]))
        {
            Application.Quit(2);
            yield break;
        }

        string output = args[index + 1];
        Application.runInBackground = true;
        const string sceneName = "SCN_DevPlayground";
        yield return SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Additive);
        var content = SceneManager.GetSceneByName(sceneName);
        var camera = content.isLoaded ? content.GetRootGameObjects()
            .SelectMany(root => root.GetComponentsInChildren<Camera>(true))
            .FirstOrDefault(candidate => candidate.isActiveAndEnabled) : null;
        var pipeline = GraphicsSettings.currentRenderPipeline;
        string pipelineType = pipeline ? pipeline.GetType().FullName : "";
        bool passed = camera && pipelineType == "UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset";
        File.WriteAllText(output + ".json", JsonUtility.ToJson(new Result
        {
            passed = passed, cameraName = camera ? camera.name : "", pipeline = pipelineType,
            unityVersion = Application.unityVersion
        }, true));
        Application.Quit(passed ? 0 : 1);
    }

    /// <summary>Records the fixture's active camera and selected rendering configuration.</summary>
    [Serializable]
    private sealed class Result
    {
        public bool passed;
        public string cameraName, pipeline, unityVersion;
    }
}
