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
    /// <summary>Standalone and God-embedded create-only network setup, configuration and budget review using the canonical Forge theme and Odin draft inspector.</summary>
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
            _message = Text("Explicit 2–8 player client-host setup. Local Tugboat and optional FishySteamworks share host-authoritative predicted movement. Native Steam acceptance remains separate."); rootVisualElement.Add(_message);
            _summary = Text(""); rootVisualElement.Add(_summary);
            var tabs = new Toolbar();
            foreach (string title in new[] { "Setup", "Configuration", "Budget review", "Help" })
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
            Draw("Setup");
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
            if (tab == "Setup")
            {
                var section = Section("Host / join setup", "Setup");
                section.Controls.Add(Text("Create assets once, then place the generated Session Controls prefab in retained SCN_BigBang. Enter Play and choose Host or Join. No connection starts during setup. Existing assets and scenes are preserved."));
                section.Controls.Add(new Button(() => CreateNetworkAssets(false)) { text = "Create local Tugboat assets", name = "multiplayer_create_local" });
                section.Controls.Add(new Button(() => CreateNetworkAssets(true)) { text = "Create Steam P2P assets", name = "multiplayer_create_steam" });
                section.Controls.Add(Text("Local: " + MultiplayerNetworkSetup.LocalRoot + "\nSteam: " + MultiplayerNetworkSetup.SteamRoot + "\n\nSteam needs the separately acquired FishySteamworks transport, Steamworks.NET, and the Steam brick owning a READY native session. Join uses the host SteamID64. Local tests cannot establish Steam acceptance."));
                section.Controls.Add(Text("Latency defaults: 60 Hz simulation, 30 Hz authoritative snapshots, two-byte input axes, millimetre positions, unreliable movement, bounded prediction queues. Budget review targets remain provisional; measure actual transport behavior."));
            }
            else if (tab == "Configuration")
            {
                var section = Section("Co-op configuration", "Configuration");
                section.Controls.Add(ForgeAuthoringPresentation.Callout("Information", "The next brick start freezes player capacity and simulation/snapshot cadence. Setup bakes visual smoothing on generated pawn assets. Remaining latency/upload/queue values are review targets. Saving opens no connection.", FORGE_AUTHORING_SEVERITY.INFORMATION));
                section.Controls.Add(new IMGUIContainer(() => {
                    if (!_inspector) return;
                    using (var change = new EditorGUI.ChangeCheckScope()) { _inspector.OnInspectorGUI(); if (change.changed) Changed(); }
                }));
                _save = new Button(Save) { text = "Save multiplayer defaults", name = "multiplayer_save_defaults" }; section.Controls.Add(_save);
                section.Controls.Add(new Button(Reload) { text = "Reload saved defaults…" });
                _saveReason = Text(""); section.Controls.Add(_saveReason);
            }
            else if (tab == "Budget review")
            {
                var section = Section("Timing and host upload estimates", "Budget");
                var input = new DoubleField("Payload bytes per remote / second") { value = _estimatedPayload };
                input.RegisterValueChangedCallback(evt => { _estimatedPayload = evt.newValue; Estimate(); }); section.Controls.Add(input);
                _estimate = Text(""); section.Controls.Add(_estimate); Estimate();
                section.Controls.Add(ForgeAuthoringPresentation.Callout("Warning", "Payload estimates exclude protocol headers, acknowledgements, retries and bursts. Passing this estimate cannot establish measured upload. Runtime session status supplies actual FishNet RTT and received segments; wire upload, packet loss and reliable queue age require separate measurement.", FORGE_AUTHORING_SEVERITY.WARNING));
            }
            else
            {
                var section = Section("Help", "Help");
                section.Controls.Add(Text("1. Install the documented pinned FishNet dependency alongside God and licensed libraries. Use Configuration to save defaults before creating assets.\n\n2. Setup > Create local Tugboat assets creates an inactive network root, predicted pawn, Input System actions, explicit spawnables and Session Controls prefab. Place the controls prefab in retained SCN_BigBang and save that scene. Keep it first in the Windows Build Profile.\n\n3. Enter Play and choose Host. Join another build using localhost or the host LAN address. Use WASD or left stick. Host counts as one player. Leave on the host ends the session; Join is always explicit.\n\n4. Steam setup requires separately imported FishySteamworks and Steamworks.NET. The Steam brick owns initialization/callbacks/shutdown and must report READY before Host/Join. Join uses the host SteamID64. Never add another SteamManager.\n\n5. The example is bounded plane movement without collision/combat. FishNet validates owner prediction; the host clamps input, speed, bounds and authoritative steps. Compatibility and initial scene readiness precede spawn. Reliable traffic carries admission; movement uses unreliable delivery.\n\nExtensions: resolve MultiplayerSessionService through God for Host/Join/Leave, state and measured RTT. MultiplayerPreparationService remains supported for estimates. SubmitInput feeds owner intent through the same prediction path. Change the profile compatibility ID when extending gameplay.\n\nSee package GettingStarted.md, Architecture.md, Latency.md and SteamIntegration.md. Host migration, lobby/invites and game-specific authentication are not implemented. Budget estimates and local loopback results cannot certify Internet or Steam latency."));
            }
            RefreshGate();
        }
        private void CreateNetworkAssets(bool steam)
        {
            try { var profile = MultiplayerNetworkSetup.Create(steam); _message.text = "Created " + AssetDatabase.GetAssetPath(profile) + ". Place the generated Session Controls prefab in SCN_BigBang, save, and enter Play."; }
            catch (Exception error) { _message.text = "Setup stopped; existing content preserved. " + error.Message; }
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
