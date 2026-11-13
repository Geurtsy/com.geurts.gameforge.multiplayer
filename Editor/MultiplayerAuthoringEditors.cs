// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;
using Geurts.GameForge.God.Editor;
using Geurts.GameForge.Multiplayer.FishNet;
using UnityEditor;

namespace Geurts.GameForge.Multiplayer.Editor
{
    /// <summary>Provides shared themed Odin configuration, Help and live validation for the no-code session owner.</summary>
    [CustomEditor(typeof(MultiplayerSessionController)), CanEditMultipleObjects]
    internal sealed class MultiplayerSessionControllerEditor : ForgeThemedEditor
    {
        protected override string Help => "Purpose: host, join and stop a FishNet session without game-specific code.\n\nSetup: put one controller in the retained SCN_BigBang scene, assign inactive network templates and a shared protocol definition, and enable Multiplayer in God. Review transport defaults in Tools → Geurts Game Forge → Multiplayer.\n\nUse: enter Play, choose Host on one process and Join on another with the same session identity and host address. Local mode needs no Steam. Stop retains your configuration. Wire Connected, Disconnected and Failed to game presentation through UnityEvents.\n\nProblems: check the visible status and prerequisites. Steam mode never falls back to Tugboat. For LAN testing, explicitly select the host bind address in module settings. Host migration is not implemented.\n\nExtensions: Configure and the same Host/Join/Stop methods are public. Manager exposes supported FishNet behavior; Connection exposes bounded game protocol messages. The game owns serialization, spawning and authoritative permissions.";

        /// <summary>Checks all selected controllers before any authoring section is opened.</summary>
        protected override IEnumerable<ForgeAuthoringObjectResult> EvaluateAuthoring()
        {
            foreach (var item in targets)
            {
                string issue = ((MultiplayerSessionController)item).ValidateConfiguration();
                yield return ForgeAuthoringObjectResult.Checked(item, issue.Length == 0 ? Array.Empty<ForgeAuthoringFinding>() : new[]
                { ForgeAuthoringFinding.Detailed("Connection", "Session configuration", issue, ruleId: "session_configuration", ownerPackageId: MultiplayerBrick.PackageId).ForObject(item) });
            }
        }
    }

    /// <summary>Shows duplicate, missing and out-of-range wire rules through the canonical themed Odin inspector.</summary>
    [CustomEditor(typeof(MultiplayerProtocolDefinition)), CanEditMultipleObjects]
    internal sealed class MultiplayerProtocolDefinitionEditor : ForgeThemedEditor
    {
        protected override string Help => "Define unique operation numbers, delivery lanes, payload bounds and sender direction. Assign this same definition to each peer's session controller. Zero and 65535 are reserved. The default control operation permits bounded custom data, not gameplay authorization. CreateContract exposes the same immutable validation path to code. Stop active sessions before editing; existing connections retain their captured protocol.";

        /// <summary>Validates every selected protocol without mutating it or starting transport services.</summary>
        protected override IEnumerable<ForgeAuthoringObjectResult> EvaluateAuthoring()
        {
            foreach (var item in targets)
            {
                string issue = ((MultiplayerProtocolDefinition)item).Validate();
                yield return ForgeAuthoringObjectResult.Checked(item, issue.Length == 0 ? Array.Empty<ForgeAuthoringFinding>() : new[]
                { ForgeAuthoringFinding.Detailed("Messages", "Operation rules", issue, ruleId: "protocol_definition", ownerPackageId: MultiplayerBrick.PackageId).ForObject(item, "_messages") });
            }
        }
    }

    /// <summary>Inspects both required transport templates without loading native Steam or changing prefab data.</summary>
    [CustomEditor(typeof(MultiplayerNetworkConfiguration)), CanEditMultipleObjects]
    internal sealed class MultiplayerNetworkConfigurationEditor : ForgeThemedEditor
    {
        protected override string Help => "Create inactive templates through Tools → Geurts Game Forge → Multiplayer. Assign both local Tugboat and Steam FishySteamworks references and their prefab collection. The controller owns the activated copy in the retained bootstrap. Configure native mode, AppID and local port in God-managed Multiplayer settings. Template presence does not verify native Steam. Existing assets and the legacy CreateAt API remain supported; new setup uses CreateCanonicalAt.";

        /// <summary>Reports required template references independently of collapsed Inspector sections.</summary>
        protected override IEnumerable<ForgeAuthoringObjectResult> EvaluateAuthoring()
        {
            foreach (var item in targets)
            {
                var configuration = (MultiplayerNetworkConfiguration)item;
                var findings = new List<ForgeAuthoringFinding>();
                if (!configuration.LocalTemplate || configuration.LocalTemplate.gameObject.activeSelf || !configuration.LocalTemplate.SpawnablePrefabs)
                    findings.Add(ForgeAuthoringFinding.Detailed("Templates", "Local template", "Assign an inactive Tugboat manager with its prefab collection.").ForObject(item, "LocalTemplate"));
                if (!configuration.SteamTemplate || configuration.SteamTemplate.gameObject.activeSelf || !configuration.SteamTemplate.SpawnablePrefabs)
                    findings.Add(ForgeAuthoringFinding.Detailed("Templates", "Steam template", "Assign an inactive FishySteamworks manager with its prefab collection.").ForObject(item, "SteamTemplate"));
                yield return ForgeAuthoringObjectResult.Checked(item, findings.ToArray());
            }
        }
    }
}
