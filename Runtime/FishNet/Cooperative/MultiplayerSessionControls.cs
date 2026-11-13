// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using Geurts.GameForge.Multiplayer.FishNet;
using Geurts.GameForge.God;
using Sirenix.OdinInspector;
using UnityEngine;

namespace Geurts.GameForge.Multiplayer.Cooperative
{
    /// <summary>No-code Host, Join and Leave bindings for UI events and Play Mode Inspector buttons; connections are always explicit.</summary>
    public sealed class MultiplayerSessionControls : MonoBehaviour
    {
        [ForgeSection("Session"), BoxGroup("Session/Values", false), Required, SerializeField, Tooltip("Reviewed network profile. The setup tool creates separate local and optional Steam profiles.")]
        private MultiplayerNetworkProfile _profile = null;
        [ForgeSection("Session"), BoxGroup("Session/Values", false), SerializeField, Tooltip("Host IP/DNS for Tugboat, or exact host SteamID64 for Steam P2P. No lobby discovery is implied.")]
        private string _address = "localhost";
        [ForgeSection("Session"), BoxGroup("Session/Values", false), SerializeField, Range(1, 65535), Tooltip("Local UDP port. Steam P2P uses this as its configured virtual port.")]
        private int _port = 7770;
        public MultiplayerNetworkProfile Profile => _profile;
        public string Address { get => _address; set => _address = value; }
        public string LastAction { get; private set; } = "Choose Host or Join.";
        [ShowInInspector, ReadOnly, BoxGroup("Session/Status", false)]
        private string SessionResult => Session?.Result ?? "Enable the Multiplayer brick in God.";
        private MultiplayerSessionService _session;
        public MultiplayerSessionService Session => _session;
        /// <summary>Assigns typed profile and endpoint values while stopped; Host/Join retain the same validation as Inspector actions.</summary>
        public void Configure(MultiplayerNetworkProfile profile, string address = "127.0.0.1", ushort port = 7770)
        {
            if (_session != null && _session.State != COOP_SESSION_STATE.IDLE && _session.State != COOP_SESSION_STATE.FAILED && _session.State != COOP_SESSION_STATE.DISPOSED)
                throw new InvalidOperationException("Leave the current cooperative session before changing controls.");
            _profile = profile; _address = address; _port = port;
        }
        /// <summary>Releases this component's session when its bootstrap owner disables or unloads.</summary>
        private void OnDisable() { _session?.Dispose(); _session = null; }
        /// <summary>Explicitly starts the host and its local client through God.</summary>
        [Button, DisableInEditorMode, BoxGroup("Session/Actions", false)]
        public void Host() => Act(session => session.Host(_profile, CheckedPort()));
        /// <summary>Explicitly joins the authored address through God.</summary>
        [Button, DisableInEditorMode, BoxGroup("Session/Actions", false)]
        public void Join() => Act(session => session.Join(_profile, _address, CheckedPort()));
        /// <summary>Explicitly leaves; hosting players end the current session for all clients.</summary>
        [Button, DisableInEditorMode, BoxGroup("Session/Actions", false)]
        public void Leave() => Act(session => session.Leave());
        /// <summary>Rejects invalid authored ports before starting a session.</summary>
        private ushort CheckedPort() { if (_port < 1 || _port > 65535) throw new InvalidOperationException("Port must be 1–65535."); return (ushort)_port; }
        /// <summary>Uses God defaults and the same owned cooperative service for explicit UI actions.</summary>
        private void Act(Action<MultiplayerSessionService> action)
        {
            try
            {
                if (BrickHost.Current == null || !BrickHost.Current.TryGet<IGameForgeMultiplayerService>(out var service))
                    throw new InvalidOperationException("Enable Multiplayer in God and enter Play from SCN_BigBang.");
                if (_session == null || _session.State == COOP_SESSION_STATE.DISPOSED) _session = new MultiplayerSessionService(service.Configuration);
                action(_session); LastAction = _session.Result;
            }
            catch (Exception error) { LastAction = error.Message; }
        }
    }
}
