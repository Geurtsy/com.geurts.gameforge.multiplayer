// IMPORTANT: Follow GeurtsTechnicalTechnique and GeurtsFolderStructureTechnique.
using System;
using System.IO;
using Geurts.GameForge.God.Editor;
using Geurts.GameForge.Multiplayer;
using Geurts.GameForge.Multiplayer.Editor;
using Geurts.GameForge.Multiplayer.FishNet;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>Captures production UI on a caller-owned inactive desktop; never sends input or activates a desktop.</summary>
public sealed class MultiplayerAppearance : EditorWindow
{
    private static MultiplayerWindow _tool;
    private static MultiplayerAppearance _review;
    private static int _stage;
    private static double _next;
    private static string _output;
    private UnityEditor.Editor _inspector;
    private Vector2 _scroll;
    private static MultiplayerProtocolDefinition _invalid;

    /// <summary>Requires the marked silent fixture. The launcher must keep its dedicated desktop inactive.</summary>
    public static void Run()
    {
        string root = Path.GetDirectoryName(Application.dataPath);
        if (!File.Exists(Path.Combine(root, ".geurts-multiplayer-fixture")) || Array.IndexOf(Environment.GetCommandLineArgs(), "-disable-audio") < 0)
            throw new InvalidOperationException("Disposable silent fixture required.");
        _output = Path.Combine(root, "Appearance"); Directory.CreateDirectory(_output);
        EditorSceneManager.OpenScene(MultiplayerValidation.Bootstrap, OpenSceneMode.Single);
        _tool = CreateInstance<MultiplayerWindow>(); _tool.ShowUtility();
        _tool.position = new Rect(80, 80, 900, 1000);
        _next = EditorApplication.timeSinceStartup + 3; EditorApplication.update += Tick;
    }

    /// <summary>Waits for actual native repaint/layout, captures each selected state, then closes the owned Editor.</summary>
    private static void Tick()
    {
        if (EditorApplication.timeSinceStartup < _next) return;
        try
        {
            if (_stage == 0) Capture(_tool, "Window-MissingReferences-900");
            if (_stage == 1) Capture(_tool, "Window-Configured-900");
            if (_stage == 2) Capture(_tool, "Window-Configured-440");
            if (_stage == 3) Capture(_tool, "Window-Help-440");
            if (_stage == 4) Capture(_review, "Controller-720");
            if (_stage == 5) Capture(_review, "Controller-320");
            if (_stage == 6) Capture(_review, "Protocol-Invalid-320");
            if (_stage == 7) Capture(_review, "Protocol-Help-320");
            if (_stage == 8) Capture(_review, "Protocol-720");
            if (_stage == 9) Capture(_review, "Protocol-320");
            if (_stage == 10) Capture(_review, "Configuration-720");
            if (_stage == 11) Capture(_review, "Configuration-320");
            _stage++;
            if (_stage == 1)
            {
                var fields = _tool.rootVisualElement.Query<UnityEditor.UIElements.ObjectField>().ToList();
                fields.Find(field => field.label == "Network configuration").value = Resources.Load<MultiplayerNetworkConfiguration>("GeurtsMultiplayer/DATA_Multiplayer_Qualification");
                fields.Find(field => field.label == "Protocol definition").value = Resources.Load<MultiplayerProtocolDefinition>("GeurtsMultiplayer/DATA_Multiplayer_Protocol");
            }
            if (_stage == 2) _tool.position = new Rect(80, 80, 440, 1000);
            if (_stage == 3)
            {
                _tool.rootVisualElement.Query<Foldout>().ForEach(foldout => foldout.value = foldout.name == "Help");
                var scroll = _tool.rootVisualElement.Q<ScrollView>(); scroll.verticalScroller.value = scroll.verticalScroller.highValue;
            }
            if (_stage == 4)
            {
                _tool.Close(); _tool = null; _review = CreateInstance<MultiplayerAppearance>(); _review.ShowUtility();
                _review.position = new Rect(80, 80, 720, 1000);
                _review._inspector = UnityEditor.Editor.CreateEditor(UnityEngine.Object.FindAnyObjectByType<MultiplayerSessionController>());
                if (!_review._inspector) throw new InvalidOperationException("The authored bootstrap controller must be loaded before inspection.");
            }
            if (_stage == 5) _review.position = new Rect(80, 80, 320, 1000);
            if (_stage == 6)
            {
                DestroyImmediate(_review._inspector); _invalid = CreateInstance<MultiplayerProtocolDefinition>();
                var data = new SerializedObject(_invalid); data.FindProperty("_messages").arraySize = 0; data.ApplyModifiedPropertiesWithoutUndo();
                _review._inspector = UnityEditor.Editor.CreateEditor(_invalid);
            }
            if (_stage == 7)
                typeof(ForgeThemedEditor).GetField("_helpExpanded", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(_review._inspector, true);
            if (_stage == 8)
            {
                DestroyImmediate(_review._inspector); _review.position = new Rect(80, 80, 720, 1000);
                _review._inspector = UnityEditor.Editor.CreateEditor(Resources.Load<MultiplayerProtocolDefinition>("GeurtsMultiplayer/DATA_Multiplayer_Protocol"));
            }
            if (_stage == 9) _review.position = new Rect(80, 80, 320, 1000);
            if (_stage == 10)
            {
                DestroyImmediate(_review._inspector); _review.position = new Rect(80, 80, 720, 1000);
                _review._inspector = UnityEditor.Editor.CreateEditor(Resources.Load<MultiplayerNetworkConfiguration>("GeurtsMultiplayer/DATA_Multiplayer_Qualification"));
            }
            if (_stage == 11) _review.position = new Rect(80, 80, 320, 1000);
            if (_stage == 12)
            {
                DestroyImmediate(_review._inspector); _review.Close(); DestroyImmediate(_invalid);
                File.WriteAllText(Path.Combine(_output, "CaptureComplete.json"), "{\"captures\":12,\"reviewPending\":true,\"inputSent\":false}");
                EditorApplication.update -= Tick; EditorApplication.Exit(0); return;
            }
            _next = EditorApplication.timeSinceStartup + 2;
            if (_tool) _tool.Repaint(); if (_review) _review.Repaint();
        }
        catch (Exception error)
        {
            File.WriteAllText(Path.Combine(_output, "CaptureFailure.txt"), error.ToString());
            EditorApplication.update -= Tick; EditorApplication.Exit(1);
        }
    }

    /// <summary>Draws the production custom Odin inspector without substituting its authoring controls.</summary>
    private void OnGUI()
    {
        _scroll = EditorGUILayout.BeginScrollView(_scroll); if (_inspector) _inspector.OnInspectorGUI(); EditorGUILayout.EndScrollView();
    }

    /// <summary>Uses the native window renderer, not a synthetic replacement of its appearance.</summary>
    private static void Capture(EditorWindow window, string name)
    {
        var target = RenderTexture.GetTemporary((int)window.position.width, (int)window.position.height, 24);
        var previous = RenderTexture.active; Texture2D pixels = null;
        try
        {
            if (!InternalEditorUtility.CaptureEditorWindow(window, target)) throw new InvalidOperationException("Native Editor capture refused.");
            RenderTexture.active = target; pixels = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            pixels.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0); pixels.Apply();
            File.WriteAllBytes(Path.Combine(_output, name + ".png"), pixels.EncodeToPNG());
        }
        finally { RenderTexture.active = previous; if (pixels) DestroyImmediate(pixels); RenderTexture.ReleaseTemporary(target); }
    }
}
