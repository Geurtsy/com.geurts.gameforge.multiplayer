// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;
using Geurts.GameForge.God;
using Geurts.GameForge.God.Editor;
using Geurts.GameForge.Multiplayer.FishNet;
using Sirenix.OdinInspector;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace Geurts.GameForge.Multiplayer.Editor
{
    /// <summary>Transient Odin draft of this module's God-managed defaults.</summary>
    public sealed class MultiplayerSettingsView : ScriptableObject
    {
        [InlineProperty, HideLabel] public MultiplayerSettings settings = new MultiplayerSettings();
    }

    /// <summary>Applies God's shared authoring presentation and reports invalid drafts without changing them.</summary>
    [CustomEditor(typeof(MultiplayerSettingsView))]
    internal sealed class MultiplayerSettingsEditor : ForgeThemedEditor
    {
        /// <summary>Reports this object's actual checked settings scope.</summary>
        protected override IEnumerable<ForgeAuthoringObjectResult> EvaluateAuthoring()
        {
            foreach (var item in targets)
            {
                string issue = ((MultiplayerSettingsView)item).settings?.Validate() ?? "Load a readable draft.";
                var findings = issue.Length == 0 ? new ForgeAuthoringFinding[0] : new[]
                { ForgeAuthoringFinding.Detailed("Connection", "Launch defaults", issue, ruleId: "multiplayer_settings", ownerPackageId: MultiplayerBrick.PackageId).ForObject(item, "settings") };
                yield return ForgeAuthoringObjectResult.Checked(item, findings);
            }
        }
    }

    /// <summary>Offers passive setup help, template creation and an explicit settings save; opening never starts Steam.</summary>
    public sealed class MultiplayerWindow : EditorWindow
    {
        private const string DraftKey = "Geurts.GameForge.Multiplayer.Draft";
        private const string ConfigurationTooltip = "The network configuration asset that supplies the inactive FishNet manager templates.";
        private const string ProtocolTooltip = "The protocol definition asset that supplies this session's registered message contracts.";
        private const double LocalFoundationRefreshSeconds = 2;
        private MultiplayerSettingsView _view;
        private UnityEditor.Editor _inspector;
        private string _baseline;
        private Label _message;
        private Label _availabilityMessage;
        private ObjectField _configurationField, _protocolField;
        [SerializeField, Tooltip(ConfigurationTooltip)] private MultiplayerNetworkConfiguration _configuration;
        [SerializeField, Tooltip(ProtocolTooltip)] private MultiplayerProtocolDefinition _protocol;
        private ForgeAuthoringValidation _validation;
        private readonly List<ForgeAuthoringSection> _sections = new List<ForgeAuthoringSection>();
        private readonly List<Button> _actions = new List<Button>();
        private IVisualElementScheduledItem _availability;
        private double _nextAvailabilityCheck;
        private (BrickRegistry Registry, BRICK_STATUS? God, BRICK_STATUS? Multiplayer) _observedOwners;
        private string _busyReason;
        private Label _budgetEstimate;
        [SerializeField, Tooltip("Review-only payload estimate per remote client; this does not measure or configure transport bandwidth.")]
        private double _estimatedPayloadBytes = 4000;

        /// <summary>Opens this installed module through God's themed owner menu.</summary>
        [MenuItem("Tools/Geurts Game Forge/Multiplayer"), BrickEditorMenu(MultiplayerBrick.PackageId)]
        public static void Open() => ForgeEditorTheme.OpenWindow<MultiplayerWindow>(new Vector2(440, 400), "Multiplayer").Show();

        /// <summary>Builds the retained draft and supported public configuration actions without mutating the project.</summary>
        public void CreateGUI()
        {
            ReleaseViews();
            rootVisualElement.Clear(); ForgeEditorTheme.ApplyToolkit(rootVisualElement);
            var body = new ScrollView(); rootVisualElement.Add(body);
            body.Add(new Label("Geurts Game Forge Multiplayer"));
            body.Add(ForgeAuthoringPresentation.Callout("Information", "FishNet with built-in FishySteamworks. Opening this panel starts no connection or native Steam session.", FORGE_AUTHORING_SEVERITY.INFORMATION));
            _message = new Label(); _message.style.whiteSpace = WhiteSpace.Normal; body.Add(_message);
            _availabilityMessage = new Label(); _availabilityMessage.style.whiteSpace = WhiteSpace.Normal; body.Add(_availabilityMessage);
            try
            {
                _view = CreateInstance<MultiplayerSettingsView>(); _view.hideFlags = HideFlags.HideAndDontSave;
                string retained = SessionState.GetString(DraftKey, "");
                _view.settings = retained.Length == 0 ? MultiplayerPreparation.Load() : JsonUtility.FromJson<MultiplayerSettings>(retained);
                _baseline = retained.Length == 0 ? MultiplayerPreparation.ReadJson() : SessionState.GetString(DraftKey + ".Baseline", "");
                _inspector = UnityEditor.Editor.CreateEditor(_view);
                _validation = new ForgeAuthoringValidation(EvaluateSetup);
                var templates = Section(body, "1. Templates and bootstrap", "Templates");
                var configuration = _configurationField = new ObjectField("Network configuration") { objectType = typeof(MultiplayerNetworkConfiguration), allowSceneObjects = false, value = _configuration, tooltip = ConfigurationTooltip };
                configuration.RegisterValueChangedCallback(change => { _configuration = change.newValue as MultiplayerNetworkConfiguration; _validation.Invalidate(); });
                templates.Add(configuration);
                var protocol = _protocolField = new ObjectField("Protocol definition") { objectType = typeof(MultiplayerProtocolDefinition), allowSceneObjects = false, value = _protocol, tooltip = ProtocolTooltip };
                protocol.RegisterValueChangedCallback(change => { _protocol = change.newValue as MultiplayerProtocolDefinition; _validation.Invalidate(); });
                templates.Add(protocol);
                AddAction(templates, "Create inactive network templates", CreateTemplates);
                AddAction(templates, "Create protocol definition", CreateProtocol);
                AddAction(templates, "Add session controller to loaded bootstrap", () => MultiplayerSceneSetup.AddController(_configuration, _protocol));
                var cooperative = Section(body, "Small-party cooperative example", "Cooperative");
                cooperative.Add(ForgeAuthoringPresentation.Callout("Information", "Create a 2–8 player example with admission, server spawning, predicted movement and runtime controls. Enable Input System in Unity's Player settings for keyboard/gamepad actions. It shares Multiplayer's runtime, message protocol and Steam ownership. Place the generated Session Controls prefab in retained SCN_BigBang. Use one session workflow at a time.", FORGE_AUTHORING_SEVERITY.INFORMATION));
                AddAction(cooperative, "Create local cooperative assets", () => Geurts.GameForge.Multiplayer.Cooperative.Editor.MultiplayerNetworkSetup.Create(false));
                AddAction(cooperative, "Create Steam cooperative assets", () => Geurts.GameForge.Multiplayer.Cooperative.Editor.MultiplayerNetworkSetup.Create(true));
                var defaults = Section(body, "2. Reviewed launch defaults", "Connection");
                defaults.Add(new IMGUIContainer(() => { if (_inspector) _inspector.OnInspectorGUI(); }));
                AddAction(defaults, "Save reviewed defaults", () => { MultiplayerPreparation.Save(_view.settings, _baseline); _baseline = MultiplayerPreparation.ReadJson(); });
                AddAction(defaults, "Reload saved defaults…", ReloadDefaults);
                var budget = Section(body, "Cooperative budget review", "Budget", false);
                var payload = new DoubleField("Payload bytes per remote / second") { value = _estimatedPayloadBytes };
                payload.RegisterValueChangedCallback(change => { _estimatedPayloadBytes = change.newValue; _validation.Invalidate(); ReviewBudget(); }); budget.Add(payload);
                budget.Add(new Button(ReviewBudget) { text = "Review current draft" });
                _budgetEstimate = new Label(); _budgetEstimate.style.whiteSpace = WhiteSpace.Normal; budget.Add(_budgetEstimate);
                budget.Add(ForgeAuthoringPresentation.Callout("Warning", "Estimates exclude protocol headers, acknowledgements, retransmissions and bursts. They are not measured upload, packet loss or reliable queue age. Runtime observations remain separate.", FORGE_AUTHORING_SEVERITY.WARNING));
                ReviewBudget();
                var help = Section(body, "Help", "Help", false);
                help.Add(ForgeAuthoringPresentation.Callout("Information", "Create and assign a network configuration and protocol. Open SCN_BigBang additively, then add its controller. Review and save transport defaults. Enter Play and choose Host on the controller. Another process uses Join with the same session identity and host address. Stop before changing configuration. Connect authored objects through FishNet; custom serialization and game authorization remain supported code extensions. Ordinary Host/Join needs no game-specific code.", FORGE_AUTHORING_SEVERITY.INFORMATION));
                help.Add(ForgeAuthoringPresentation.Callout("Native Steam remains unverified", "Steam mode requires an explicitly configured matching AppID and Steam client context, and never silently falls back to Tugboat. Separate accounts/devices are a recommended native test setup, not a publication prerequisite. Use a fresh process after any native Steam attempt. Direct Host/Join does not implement lobby invitations or host migration.", FORGE_AUTHORING_SEVERITY.WARNING));
                CommandmentsIntegration.Changed += InvalidateAvailability;
                EditorApplication.projectChanged += InvalidateAvailability;
                _availability = rootVisualElement.schedule.Execute(RefreshAvailability).Every(250);
                RefreshAvailability();
            }
            catch (Exception error) { _message.text = error.Message; }
        }

        /// <summary>Creates a shared boxed foldout with findings visible before it is expanded.</summary>
        private VisualElement Section(VisualElement parent, string title, string key, bool expanded = true)
        {
            var section = new ForgeAuthoringSection(title, key, _validation, expanded, "multiplayer_" + key.ToLowerInvariant());
            _sections.Add(section); parent.Add(section.Root); return section.Controls;
        }

        /// <summary>Runs an explicit action through the same busy guards and preserves independent failure status.</summary>
        private void AddAction(VisualElement parent, string title, Action action)
        {
            var button = new Button(() =>
            {
                try
                {
                    string reason = ForgeEditorOperations.MutationReason(MultiplayerBrick.PackageId);
                    if (reason != null) throw new InvalidOperationException(reason);
                    action(); _message.text = "Completed: " + title + ". Native Steam was not started."; _validation.Invalidate();
                }
                catch (OperationCanceledException) { _message.text = "Cancelled. Existing content was preserved."; }
                catch (Exception error) { _message.text = "Failed: " + error.Message; }
            }) { text = title };
            _actions.Add(button); parent.Add(button);
        }

        /// <summary>Creates only a new protocol asset through Unity's native asset owner.</summary>
        private void CreateProtocol()
        {
            string path = EditorUtility.SaveFilePanelInProject("Create protocol", "DATA_Multiplayer_Protocol", "asset", "Choose a new asset; existing content is preserved.");
            if (string.IsNullOrEmpty(path)) throw new OperationCanceledException();
            _protocol = MultiplayerSceneSetup.CreateProtocolAt(path); _protocolField.SetValueWithoutNotify(_protocol); Selection.activeObject = _protocol;
        }

        /// <summary>Creates new canonical templates and selects the exact returned configuration in the normal no-code workflow.</summary>
        private void CreateTemplates()
        {
            string path = EditorUtility.SaveFilePanelInProject("Create network configuration", "DATA_Multiplayer_Configuration", "asset", "Choose a new asset; existing content is preserved.");
            if (string.IsNullOrEmpty(path)) throw new OperationCanceledException();
            _configuration = MultiplayerTemplateBuilder.CreateCanonicalAt(path); _configurationField.SetValueWithoutNotify(_configuration); Selection.activeObject = _configuration;
        }

        /// <summary>Reviews the current draft's timing and payload-only fan-out without saving, opening sockets or starting Steam.</summary>
        private void ReviewBudget()
        {
            if (_budgetEstimate == null) return;
            try
            {
                var budget = Geurts.GameForge.Multiplayer.Cooperative.MultiplayerBudget.Evaluate(_view?.settings?.cooperative, _estimatedPayloadBytes);
                _budgetEstimate.text = $"Estimated tick interval: {budget.TickMilliseconds:F2} ms\nEstimated snapshot interval: {budget.SnapshotMilliseconds:F2} ms\nPlanned interpolation: {budget.InterpolationMilliseconds:F2} ms\nEstimated host payload: {budget.HostPayloadKilobitsPerSecond:F2} kbit/s\n" +
                    (budget.PayloadAloneExceedsUploadBudget ? "Warning: payload alone exceeds the review budget." : "Payload estimate is within the review budget; actual total upload remains unmeasured.");
            }
            catch (ArgumentException error) { _budgetEstimate.text = "Estimate unavailable: " + error.Message; }
        }

        /// <summary>Discards only the transient draft after an explicit choice and reloads one exact saved payload for stale-write protection.</summary>
        private void ReloadDefaults()
        {
            int choice = EditorUtility.DisplayDialogComplex("Reload Multiplayer defaults?", "Discard this window's unsaved draft and read the saved Multiplayer defaults?", "Keep editing", "Cancel", "Discard and reload");
            if (choice != 2) throw new OperationCanceledException();
            string payload = MultiplayerPreparation.Store.Read(MultiplayerBrick.PackageId).json;
            if (!string.IsNullOrEmpty(payload)) BrickSettingsStore.ValidateJson<MultiplayerSettings>(payload);
            var settings = string.IsNullOrEmpty(payload) ? new MultiplayerSettings() : JsonUtility.FromJson<MultiplayerSettings>(payload);
            if (settings.Validate().Length != 0) throw new InvalidOperationException(settings.Validate());
            _view.settings = settings; _baseline = payload;
            if (_inspector) DestroyImmediate(_inspector); _inspector = UnityEditor.Editor.CreateEditor(_view);
            ReviewBudget();
        }

        /// <summary>Checks setup independently of drawn controls, retaining warning summaries on collapsed sections.</summary>
        private IEnumerable<ForgeAuthoringObjectResult> EvaluateSetup()
        {
            var findings = new List<ForgeAuthoringFinding>();
            string issue = _view?.settings?.Validate() ?? "Load readable Multiplayer defaults.";
            if (issue.Length > 0) findings.Add(ForgeAuthoringFinding.Detailed("Connection", "Launch defaults", issue));
            if (double.IsNaN(_estimatedPayloadBytes) || double.IsInfinity(_estimatedPayloadBytes) || _estimatedPayloadBytes < 0 || _estimatedPayloadBytes > 1e12)
                findings.Add(ForgeAuthoringFinding.Detailed("Budget", "Payload estimate", "Enter a finite payload estimate from zero through 1e12 bytes per remote client per second."));
            if (!_configuration) findings.Add(ForgeAuthoringFinding.Detailed("Templates", "Network configuration", "Create or select inactive manager templates.", FORGE_AUTHORING_SEVERITY.WARNING));
            if (!_protocol) findings.Add(ForgeAuthoringFinding.Detailed("Templates", "Protocol definition", "Create or select a protocol definition.", FORGE_AUTHORING_SEVERITY.WARNING));
            else
            {
                string protocolIssue = _protocol.Validate();
                if (protocolIssue.Length > 0) findings.Add(ForgeAuthoringFinding.Detailed("Templates", "Protocol definition", protocolIssue));
            }
            yield return new ForgeAuthoringObjectResult("Multiplayer setup", FORGE_AUTHORING_STATE.CHECKED, findings,
                "Authoring only; native Steam and runtime readiness remain separate.");
        }

        /// <summary>Refreshes shared conflicts and owner lifecycle promptly while limiting repeated foundation file checks.</summary>
        private void RefreshAvailability()
        {
            string conflict = ForgeEditorOperations.UnavailableReason;
            if (conflict != null)
            {
                InvalidateAvailability();
                ShowAvailability(conflict);
                return;
            }

            var registry = BrickHost.Current;
            var owners = (registry, registry?.Find(BrickHost.GodId)?.Status, registry?.Find(MultiplayerBrick.PackageId)?.Status);
            double now = EditorApplication.timeSinceStartup;
            if (now < _nextAvailabilityCheck && owners == _observedOwners) return;

            _observedOwners = owners;
            _nextAvailabilityCheck = now + LocalFoundationRefreshSeconds;
            // External edits may raise no Unity event. Recheck periodically while attached.
            // Explicit action callbacks always run the full current guard independently.
            ShowAvailability(ForgeEditorOperations.MutationReason(MultiplayerBrick.PackageId));
        }

        /// <summary>Requests a full readiness check on the next attached panel refresh.</summary>
        private void InvalidateAvailability() => _nextAvailabilityCheck = 0;

        /// <summary>Updates the disabled explanation and applies enabled state only when it changes.</summary>
        /// <param name="reason">The current blocking reason, or null when actions are enabled.</param>
        private void ShowAvailability(string reason)
        {
            if (reason == _busyReason) return;
            if ((reason == null) != (_busyReason == null))
                foreach (var button in _actions) button.SetEnabled(reason == null);
            _busyReason = reason;
            _availabilityMessage.text = reason ?? "";
        }

        /// <summary>Retains unsaved values for this Editor session while releasing only transient inspection objects.</summary>
        private void ReleaseViews()
        {
            _availability?.Pause(); _availability = null;
            CommandmentsIntegration.Changed -= InvalidateAvailability;
            EditorApplication.projectChanged -= InvalidateAvailability;
            _busyReason = null;
            _observedOwners = default;
            InvalidateAvailability();
            foreach (var section in _sections) section.Dispose(); _sections.Clear(); _actions.Clear();
            _validation?.Dispose(); _validation = null;
            if (_view) { SessionState.SetString(DraftKey, JsonUtility.ToJson(_view.settings)); SessionState.SetString(DraftKey + ".Baseline", _baseline ?? ""); }
            if (_inspector) DestroyImmediate(_inspector); if (_view) DestroyImmediate(_view);
            _inspector = null; _view = null;
        }

        /// <summary>Releases only this view's objects; standalone and God-embedded views remain independent.</summary>
        private void OnDisable() { ReleaseViews(); }
    }
}
