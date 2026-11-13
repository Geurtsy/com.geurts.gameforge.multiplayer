// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using UnityEngine;
using UnityEngine.UIElements;

namespace Geurts.GameForge.Multiplayer.Cooperative
{
    /// <summary>Minimal runtime UI Toolkit sample for explicit Host, Join and Leave; owns only its document controls.</summary>
    [RequireComponent(typeof(UIDocument), typeof(MultiplayerSessionControls))]
    public sealed class MultiplayerSessionPanel : MonoBehaviour
    {
        private MultiplayerSessionControls _controls;
        private VisualElement _panel;
        private Label _status;
        private Button _host, _join, _leave;
        private IVisualElementScheduledItem _refresh;
        /// <summary>Builds local runtime controls without starting any network session.</summary>
        private void OnEnable()
        {
            _controls = GetComponent<MultiplayerSessionControls>();
            var root = GetComponent<UIDocument>().rootVisualElement;
            if (root == null) return;
            _panel = new VisualElement { name = "coop_session_panel" };
            _panel.style.width = 340; _panel.style.paddingLeft = 16; _panel.style.paddingRight = 16;
            _panel.style.paddingTop = 16; _panel.style.paddingBottom = 16; _panel.style.marginLeft = 16; _panel.style.marginTop = 16;
            _panel.style.backgroundColor = new Color(.04f, .07f, .06f, .96f); _panel.style.color = Color.white;
            _panel.Add(new Label("Co-op · 2–8 players"));
            var address = new TextField("Host address") { value = _controls.Address, name = "coop_host_address" };
            address.RegisterValueChangedCallback(change => _controls.Address = change.newValue); _panel.Add(address);
            _host = new Button(_controls.Host) { text = "Host", name = "coop_host" };
            _join = new Button(_controls.Join) { text = "Join", name = "coop_join" };
            _leave = new Button(_controls.Leave) { text = "Leave", name = "coop_leave" };
            _panel.Add(_host); _panel.Add(_join); _panel.Add(_leave);
            _status = new Label { name = "coop_status" }; _status.style.whiteSpace = WhiteSpace.Normal; _status.style.marginTop = 8; _panel.Add(_status);
            var help = new Label("WASD / left stick to move. The host leaving ends this session."); help.style.whiteSpace = WhiteSpace.Normal; help.style.marginTop = 8; _panel.Add(help);
            root.Add(_panel); _refresh = _panel.schedule.Execute(Refresh).Every(250); Refresh();
        }
        /// <summary>Displays actual session state and observed round-trip timing.</summary>
        private void Refresh()
        {
            var session = _controls.Session;
            bool idle = session == null || session.State == COOP_SESSION_STATE.IDLE || session.State == COOP_SESSION_STATE.FAILED || session.State == COOP_SESSION_STATE.DISPOSED;
            _host.SetEnabled(idle); _join.SetEnabled(idle); _leave.SetEnabled(session != null && !idle && session.State != COOP_SESSION_STATE.LEAVING);
            string latency = session != null && session.Latency.HasSamples ? $"\nObserved RTT p95: {session.Latency.P95Milliseconds:F0} ms" : "";
            _status.text = _controls.LastAction + (session == null ? "\nChoose Host or Join with Multiplayer enabled in God." : "\n" + session.Result + latency);
        }
        /// <summary>Releases scheduled refreshes and only this component's visual elements.</summary>
        private void OnDisable() { _refresh?.Pause(); _refresh = null; _panel?.RemoveFromHierarchy(); _panel = null; }
    }
}
