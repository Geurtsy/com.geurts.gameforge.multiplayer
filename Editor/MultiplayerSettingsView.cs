// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System.Collections.Generic;
using Geurts.GameForge.God.Editor;
using Sirenix.OdinInspector;
using UnityEditor;
using UnityEngine;

namespace Geurts.GameForge.MultiplayerPrayers.Editor
{
    /// <summary>Transient Odin configuration draft; only an explicit window save writes the owning God settings file.</summary>
    public sealed class MultiplayerSettingsView : ScriptableObject
    {
        [InlineProperty, HideLabel, Tooltip("Provisional co-op configuration. Saving changes defaults on the next God start; no networking starts.")]
        public MultiplayerConfiguration configuration = new MultiplayerConfiguration();
    }

    [CustomEditor(typeof(MultiplayerSettingsView))]
    internal sealed class MultiplayerSettingsEditor : ForgeThemedEditor
    {
        protected override string Help => "Review 2–8 player co-op defaults, then use Save multiplayer defaults in the owning window. God owns settings; invalid values are rejected without repair. The next brick start freezes capacity and simulation/snapshot cadence. Setup bakes visual interpolation only into newly generated prefabs; existing content is preserved. RTT, loss, upload and queue thresholds remain review targets. For example, 60 Hz simulation and 30 Hz snapshots use separate 16.67 ms and 33.33 ms intervals. Use Setup to create assets, place Session Controls in retained bootstrap and explicitly Host or Join in Play. Resolve MultiplayerSessionService through God for supported extensions. See GettingStarted.md and Latency.md; never create a competing manager.";
        protected override IEnumerable<ForgeAuthoringObjectResult> EvaluateAuthoring()
        {
            foreach (Object item in targets) yield return MultiplayerAuthoring.Evaluate((MultiplayerSettingsView)item);
        }
    }

    internal static class MultiplayerAuthoring
    {
        internal static ForgeAuthoringObjectResult Evaluate(MultiplayerSettingsView view)
        {
            string issue = view && view.configuration != null ? view.configuration.ValidateSettings() : "Load a readable multiplayer configuration before saving.";
            var findings = issue.Length == 0 ? new ForgeAuthoringFinding[0] : new[] {
                ForgeAuthoringFinding.Detailed("Configuration", "Co-op defaults", issue,
                    ruleId: "multiplayer_configuration", ownerPackageId: MultiplayerPrayersBrick.PackageId,
                    remedy: "Correct the draft; existing saved data is preserved.").ForObject(view, "configuration") };
            return ForgeAuthoringObjectResult.Checked(view, findings);
        }
    }
}
