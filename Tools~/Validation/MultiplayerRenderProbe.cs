// IMPORTANT: Follow GeurtsTechnicalTechnique and GeurtsFolderStructureTechnique. Disposable fixture only.
using System;
using System.Collections;
using System.IO;
using System.Security.Cryptography;
using Geurts.GameForge.God;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>Exercises the selected real URP renderer in an explicitly requested silent standalone qualification process.</summary>
public sealed class MultiplayerRenderProbe : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void StartExplicitProbe()
    {
        var args = Environment.GetCommandLineArgs();
        if (Application.isEditor || Array.IndexOf(args, "-geurts-render-fixture") < 0 || Array.IndexOf(args, "-disable-audio") < 0) return;
        var root = new GameObject("CTRL_Rendering_Qualification"); SceneManager.MoveGameObjectToScene(root, ForgeBootstrap.RequireOwnershipScene());
        root.AddComponent<MultiplayerRenderProbe>();
    }

    /// <summary>Loads authored native mesh/material/camera references, renders actual pixels, records the output and releases its target.</summary>
    private IEnumerator Start()
    {
        var args = Environment.GetCommandLineArgs(); int index = Array.IndexOf(args, "-geurts-render-output");
        if (index < 0 || index + 1 >= args.Length || !Path.IsPathRooted(args[index + 1])) { Application.Quit(2); yield break; }
        string output = args[index + 1]; Application.runInBackground = true;
        yield return SceneManager.LoadSceneAsync("SCN_DevPlayground", LoadSceneMode.Additive);
        var camera = UnityEngine.Object.FindAnyObjectByType<Camera>();
        if (!camera || !GraphicsSettings.defaultRenderPipeline || !GraphicsSettings.defaultRenderPipeline.GetType().FullName.Contains("UniversalRenderPipelineAsset"))
        { File.WriteAllText(output + ".json", "{\"passed\":false,\"detail\":\"Selected URP camera/pipeline is absent.\"}"); Application.Quit(1); yield break; }
        var target = new RenderTexture(512, 512, 24); target.Create(); camera.targetTexture = target;
        for (int frame = 0; frame < 10; frame++) yield return null;
        yield return new WaitForEndOfFrame();
        var previous = RenderTexture.active; RenderTexture.active = target;
        var pixels = new Texture2D(512, 512, TextureFormat.RGB24, false); pixels.ReadPixels(new Rect(0, 0, 512, 512), 0, 0); pixels.Apply();
        int green = 0; foreach (var pixel in pixels.GetPixels32()) if (pixel.g > 100 && pixel.g > pixel.r + 50 && pixel.g > pixel.b + 50) green++;
        byte[] png = pixels.EncodeToPNG(); File.WriteAllBytes(output + ".png", png);
        string digest; using (var hash = SHA256.Create()) digest = BitConverter.ToString(hash.ComputeHash(png)).Replace("-", "").ToLowerInvariant();
        RenderTexture.active = previous; camera.targetTexture = null; target.Release(); Destroy(target); Destroy(pixels);
        bool passed = green > 1000;
        File.WriteAllText(output + ".json", JsonUtility.ToJson(new Result { passed = passed, greenPixels = green, imageSha256 = digest,
            pipeline = GraphicsSettings.defaultRenderPipeline.GetType().FullName, unityVersion = Application.unityVersion, width = 512, height = 512 }));
        Application.Quit(passed ? 0 : 1);
    }

    [Serializable] private sealed class Result { public bool passed; public int greenPixels, width, height; public string imageSha256, pipeline, unityVersion; }
}
