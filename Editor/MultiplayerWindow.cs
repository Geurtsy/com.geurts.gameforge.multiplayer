// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;
using Geurts.GameForge.God.Editor;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace Geurts.GameForge.MultiplayerPrayers.Editor
{
    /// <summary>Standalone and God-embedded offline setup, budget review and Help using the canonical Forge theme and Odin draft inspector.</summary>
    public sealed class MultiplayerWindow : EditorWindow
    {
        [SerializeField, Tooltip("Unsaved draft retained across this window's script reload, without changing project settings.")]
        private string _draftJson;
        [SerializeField, Tooltip("Exact saved payload against which this window's draft is reviewed.")]
        private string _revision;
        private MultiplayerSettingsView _view;
        private UnityEditor.Editor _inspector;
        private ForgeAuthoringValidation _validation;
        private readonly List<ForgeAuthoringSection> _sections = new List<ForgeAuthoringSection>();
        private Label _message, _summary, _saveReason, _estimate;
        private Button _save;
        private ScrollView _body;
        private double _estimatedPayload = 4000;

        /// <summary>Opens the brick's existing or new themed window without changing dependencies, settings or network state.</summary>
        [MenuItem("Tools/Geurts Game Forge/Multiplayer Prayers"), BrickEditorMenu(MultiplayerPrayersBrick.PackageId)]
        public static void Open() => ForgeEditorTheme.OpenWindow<MultiplayerWindow>(new Vector2(360, 320), "Multiplayer Prayers");

        /// <summary>Builds a passive view; native Steam, packages, scenes and network connections remain outside this action.</summary>
        public void CreateGUI()
        {
            DisposeSections(); _validation?.Dispose(); rootVisualElement.Clear();
            ForgeEditorTheme.ApplyToolkit(rootVisualElement);
            rootVisualElement.Add(Text("Geurts Game Forge Multiplayer Prayers · " + MultiplayerPrayersBrick.PackageVersion));
            _message = Text("Preparation only. Hosting, joining, replication and native Steam are not implemented in 0.1.0."); rootVisualElement.Add(_message);
            _summary = Text(""); rootVisualElement.Add(_summary);
            var tabs = new Toolbar();
            foreach (string title in new[] { "Configuration", "Budget review", "Help" })
            { string selected = title; tabs.Add(new ToolbarButton(() => Draw(selected)) { text = title }); }
            rootVisualElement.Add(tabs); _body = new ScrollView(); _body.style.flexGrow = 1; rootVisualElement.Add(_body);
            _validation = new ForgeAuthoringValidation(() => new[] { MultiplayerAuthoring.Evaluate(_view) });
            try
            {
                if (string.IsNullOrEmpty(_draftJson)) { SetView(MultiplayerPreparation.Load(out _revision)); }
                else
                {
                    BrickSettingsStoreCheck(_draftJson);
                    SetView(JsonUtility.FromJson<MultiplayerConfiguration>(_draftJson));
                    _message.text = "Restored this window's unsaved draft. Save rechecks the persisted payload before writing.";
                }
            }
            catch (Exception error) { _message.text = "Configuration unavailable; saved bytes and the retained draft are preserved. " + error.Message; }
            Draw("Configuration");
        }

        private static void BrickSettingsStoreCheck(string json) => Geurts.GameForge.God.BrickSettingsStore.ValidateJson<MultiplayerConfiguration>(json);
        private static Label Text(string value)
        { var label = new Label(value); label.style.whiteSpace = WhiteSpace.Normal; label.AddToClassList("forge-description"); return label; }
        private void SetView(MultiplayerConfiguration configuration)
        {
            if (configuration == null) throw new InvalidOperationException("The draft has no readable configuration.");
            ReleaseView(); _view = CreateInstance<MultiplayerSettingsView>(); _view.hideFlags = HideFlags.HideAndDontSave;
            _view.configuration = configuration; _inspector = UnityEditor.Editor.CreateEditor(_view); Changed();
        }
        private ForgeAuthoringSection Section(string title, string id)
        {
            var section = new ForgeAuthoringSection(title, id, _validation, true, "multiplayer_" + id);
            _sections.Add(section); _body.Add(section.Root); return section;
        }
        private void Draw(string tab)
        {
            DisposeSections(); _body.Clear(); _save = null; _saveReason = null;
            if (tab == "Configuration")
            {
                var section = Section("Co-op configuration", "Configuration");
                section.Controls.Add(ForgeAuthoringPresentation.Callout("Information", "Defaults target 2–8 player action co-op. Values are provisional review budgets; saving does not apply them to FishNet or open connections.", FORGE_AUTHORING_SEVERITY.INFORMATION));
                section.Controls.Add(new IMGUIContainer(() => {
                    if (!_inspector) return;
                    using (var change = new EditorGUI.ChangeCheckScope()) { _inspector.OnInspectorGUI(); if (change.changed) Changed(); }
                }));
                _save = new Button(Save) { text = "Save preparation defaults", name = "multiplayer_save_defaults" }; section.Controls.Add(_save);
                section.Controls.Add(new Button(Reload) { text = "Reload saved defaults…" });
                _saveReason = Text(""); section.Controls.Add(_saveReason);
            }
            else if (tab == "Budget review")
            {
                var section = Section("Timing and host upload estimates", "Budget");
                var input = new DoubleField("Payload bytes per remote / second") { value = _estimatedPayload };
                input.RegisterValueChangedCallback(evt => { _estimatedPayload = evt.newValue; Estimate(); }); section.Controls.Add(input);
                _estimate = Text(""); section.Controls.Add(_estimate); Estimate();
                section.Controls.Add(ForgeAuthoringPresentation.Callout("Warning", "Payload estimates exclude protocol headers, acknowledgements, retries and bursts. Passing this estimate cannot establish a measured upload pass. No actual RTT, loss or queue measurements are available until an adapter supplies them.", FORGE_AUTHORING_SEVERITY.WARNING));
            }
            else
            {
                var section = Section("Help", "Help");
                section.Controls.Add(Text("1. Use God's installed brick menu or Tools > Geurts Game Forge > Multiplayer Prayers.\n\n2. Edit Configuration and save preparation defaults. God owns the per-brick JSON file. Invalid or newer schemas remain preserved; no reset or conversion is automatic. Reload discards a draft only after confirmation.\n\n3. Review timing and worst-case equal-recipient host upload under Budget review. Estimates and budget targets are not measured latency or enforced network limits.\n\n4. The selected implementation stack is FishNet, Tugboat for local tests, and FishySteamworks through Steamworks.NET for Steam. The Steam brick owns native initialization, callbacks and shutdown. Host/join controls will be added with the tested adapter.\n\n5. Keep the network host in retained SCN_BigBang, disable FishNet's automatic persistence before activation, and retain one God lifecycle owner. Clients submit validated inputs; the host server owns gameplay authority.\n\nPublic extensions: resolve MultiplayerPreparationService through God's existing registry, review a payload estimate, and use LatencyWindow for actual adapter-supplied RTT samples. Do not create another manager. Package Documentation~/Architecture.md, SteamIntegration.md and Validation.md describe integration boundaries and remaining acceptance gates."));
            }
            RefreshGate();
        }
        private void Estimate()
        {
            if (_estimate == null) return;
            try
            {
                var budget = MultiplayerBudget.Evaluate(_view?.configuration, _estimatedPayload);
                _estimate.text = $"Estimated tick interval: {budget.TickMilliseconds:F2} ms\nEstimated snapshot interval: {budget.SnapshotMilliseconds:F2} ms\nPlanned interpolation delay: {budget.InterpolationMilliseconds:F2} ms\nEstimated host payload upload: {budget.HostPayloadKilobitsPerSecond:F2} kbit/s\n" +
                    (budget.PayloadAloneExceedsUploadBudget ? "Warning: payload alone exceeds the provisional upload budget." : "Payload estimate is within the provisional budget; total upload remains unmeasured.");
            }
            catch (Exception error) { _estimate.text = "Estimate unavailable. " + error.Message; }
        }
        private void Save()
        {
            try { _revision = MultiplayerPreparation.Save(_view.configuration, _revision); _draftJson = JsonUtility.ToJson(_view.configuration); _message.text = "Preparation defaults saved. The next God start reads them; no transport was started or changed."; }
            catch (Exception error) { _message.text = "Save failed. " + error.Message; }
            RefreshGate();
        }
        private void Reload()
        {
            if (_view && !EditorUtility.DisplayDialog("Reload multiplayer defaults?", "Discard this window's draft and load saved preparation defaults?", "Discard and reload", "Keep editing")) return;
            try { var configuration = MultiplayerPreparation.Load(out string revision); _revision = revision; SetView(configuration); _message.text = "Loaded saved preparation defaults."; }
            catch (Exception error) { _message.text = "Reload failed; saved data and the current draft are retained. " + error.Message; }
            _validation.Invalidate(); RefreshGate();
        }
        private void Changed()
        { if (_view) _draftJson = JsonUtility.ToJson(_view.configuration); _validation?.Invalidate(); RefreshGate(); }
        private void RefreshGate()
        {
            if (_summary != null && _validation != null) _summary.text = "Configuration: " + _validation.Summary("Configuration").Text;
            string reason = ForgeEditorOperations.UnavailableReason;
            if (reason == null) reason = !_view ? "Load readable settings before saving." : _view.configuration.ValidateSettings();
            _save?.SetEnabled(string.IsNullOrEmpty(reason));
            if (_saveReason != null) _saveReason.text = string.IsNullOrEmpty(reason) ? "Save rechecks the exact persisted payload. Nothing connects automatically." : reason;
        }
        private void OnEnable() { Undo.undoRedoPerformed += Changed; EditorApplication.playModeStateChanged += PlayChanged; }
        private void PlayChanged(PlayModeStateChange state) => RefreshGate();
        private void ReleaseView() { if (_inspector) DestroyImmediate(_inspector); if (_view) DestroyImmediate(_view); _inspector = null; _view = null; }
        private void DisposeSections() { foreach (var section in _sections) section.Dispose(); _sections.Clear(); }
        private void OnDisable()
        { if (_view) _draftJson = JsonUtility.ToJson(_view.configuration); Undo.undoRedoPerformed -= Changed; EditorApplication.playModeStateChanged -= PlayChanged; DisposeSections(); _validation?.Dispose(); _validation = null; ReleaseView(); }
    }
}
