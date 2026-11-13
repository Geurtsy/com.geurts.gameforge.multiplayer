// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System.Collections.Generic;
using Geurts.GameForge.God.Editor;
using UnityEditor;
using UnityEngine;

namespace Geurts.GameForge.Multiplayer.Cooperative.Editor
{
    /// <summary>Shares the canonical Odin theme and checked authoring findings for cooperative assets.</summary>
    internal abstract class MultiplayerInspector : ForgeThemedEditor
    {
        protected override bool AllowEditing => target is MultiplayerSessionControls || !EditorApplication.isPlayingOrWillChangePlaymode;
        /// <summary>Evaluates profile and movement rules independently of expanded Inspector sections.</summary>
        protected override IEnumerable<ForgeAuthoringObjectResult> EvaluateAuthoring()
        {
            foreach (Object item in targets)
            {
                string issue = item is MultiplayerNetworkProfile profile ? profile.ValidateProfile() : item is CoopPredictedPawn pawn ? pawn.ValidatePawn() :
                    item is MultiplayerSessionControls controls ? (controls.Profile ? controls.Profile.ValidateProfile() : "Assign the generated network profile.") : "";
                var findings = string.IsNullOrEmpty(issue) ? new ForgeAuthoringFinding[0] : new[] {
                    ForgeAuthoringFinding.Detailed(item is CoopPredictedPawn ? "Movement example" : item is MultiplayerSessionControls ? "Session" : "Network profile", "Multiplayer setup", issue,
                        ruleId: "multiplayer_network_profile", ownerPackageId: MultiplayerBrick.PackageId, remedy: "Use the create-only Setup actions or correct the named authored field.").ForObject(item) };
                yield return ForgeAuthoringObjectResult.Checked(item, findings);
            }
        }
    }
    /// <summary>Explains and validates the cooperative profile at its Inspector entry point.</summary>
    [CustomEditor(typeof(MultiplayerNetworkProfile)), CanEditMultipleObjects]
    internal sealed class MultiplayerProfileInspector : MultiplayerInspector
    {
        protected override string Help => "Purpose: define one compatible local or Steam P2P client-host profile. Use Multiplayer > Create local cooperative assets first. Create Steam assets after importing the unmodified FishySteamworks transport; do not import a second SteamManager.\n\nPlace the generated Session Controls prefab in SCN_BigBang, retain that scene, and enter Play. Host starts both server and local client. Join uses the host IP/DNS or SteamID64. Leave on the host ends the session for everyone. The player cap includes the host.\n\nKeep the manager prefab inactive, disable FishNet Dont Destroy On Load and Start On Headless before Awake, and preserve the explicit spawnable list. Change Compatibility Id when replicated content or game rules change. Mismatched protocol/timing/example movement rules are rejected.\n\nUse a different profile only after disabling/re-enabling the owning brick. Steam uses Multiplayer's built-in native-session lease; the standalone Steam brick is optional. No lobby, invite, authentication-ticket or host-migration workflow is included. See Documentation~/GettingStarted.md for setup and MultiplayerSessionService for supported code extensions.";
    }
    /// <summary>Explains explicit session controls and their owned lifecycle.</summary>
    [CustomEditor(typeof(MultiplayerSessionControls)), CanEditMultipleObjects]
    internal sealed class MultiplayerControlsInspector : MultiplayerInspector
    {
        protected override string Help => "Purpose: explicit Host, Join and Leave buttons in Play Mode or UnityEvent bindings. Assign the generated Network Profile and keep one controls prefab in retained SCN_BigBang. Enter Play from that bootstrap with God and Multiplayer enabled. Host includes a local player; remote clients Join the host IP/DNS (Tugboat) or SteamID64 (Steam P2P).\n\nExample: Host on one Windows build, then Join localhost in another local build; move with WASD or a gamepad. Last Action and Session Result explain failures. Leave before retrying. A different profile requires disabling/re-enabling the brick. Select matching Steam networking defaults and an AppID explicitly; Multiplayer acquires or borrows the single native owner.\n\nCode extensions may resolve Session through this component and use Session.Connection for general protocol messages. All inputs still use the host's validated FishNet prediction path. No automatic connection, lobby discovery or host migration is provided.";
    }
    /// <summary>Explains the bounded predicted movement example and its limits.</summary>
    [CustomEditor(typeof(CoopPredictedPawn)), CanEditMultipleObjects]
    internal sealed class CoopPawnInspector : MultiplayerInspector
    {
        protected override string Help => "Purpose: demonstrate FishNet prediction/reconciliation on an XZ plane. The owner submits two quantized movement axes; the host validates unit magnitude, speed, arena bounds and one authoritative step per tick. This is an example without collision, combat or inventory.\n\nSetup generates a predicted NetworkObject, a visual child for one-tick owner smoothing and two-tick default spectator smoothing, and an Input System action with WASD/left-stick bindings. Keep these on the registered pawn prefab. The host spawns one pawn after compatibility admission and scene readiness.\n\n60 Hz simulation, 30 Hz authoritative position snapshots and unreliable movement avoid reliable movement backlog. Client local history supports recovery between snapshots. Profile or rule mismatch prevents admission.\n\nCode extensions: SubmitInput accepts owner intent through the same validation path; ReleaseSubmittedInput restores the authored action. Extend the game's permission and simulation rules deliberately and change profile compatibility identity. See Latency.md for measurement limits.";
    }
}
