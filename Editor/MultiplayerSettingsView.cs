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
