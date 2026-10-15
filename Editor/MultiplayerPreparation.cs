// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.IO;
using Geurts.GameForge.God;
using Geurts.GameForge.God.Editor;
using UnityEngine;

namespace Geurts.GameForge.MultiplayerPrayers.Editor
{
    /// <summary>Shared guarded Editor/API path for loading and explicitly saving this brick's configuration.</summary>
    public static class MultiplayerPreparation
    {
        private static BrickSettingsStore Store()
        {
            var store = new BrickSettingsStore(Path.Combine(Path.GetDirectoryName(Application.dataPath), "ProjectSettings", "GeurtsGameForge"));
            store.RegisterValidation(MultiplayerPrayersBrick.PackageId, new MultiplayerPrayersBrick().ValidateSettingsJson);
            return store;
        }

        /// <summary>Loads validated settings and their exact payload revision without writing or repairing data.</summary>
        /// <param name="revision">Saved payload used to reject a stale save draft.</param>
        /// <returns>A caller-owned configuration draft.</returns>
        public static MultiplayerConfiguration Load(out string revision)
        {
            BrickSettingsStore store = Store();
            revision = store.Read(MultiplayerPrayersBrick.PackageId).json;
            BrickSettingsStore.ValidateJson<MultiplayerConfiguration>(revision);
            var configuration = new MultiplayerConfiguration(); JsonUtility.FromJsonOverwrite(revision, configuration);
            return configuration;
        }

        /// <summary>Checks Editor eligibility, draft values and the saved revision immediately before writing this owner's settings.</summary>
        /// <param name="configuration">The complete validated draft to save.</param>
        /// <param name="expectedRevision">The exact payload returned by Load; a changed payload blocks the write.</param>
        /// <returns>The newly saved payload revision.</returns>
        public static string Save(MultiplayerConfiguration configuration, string expectedRevision)
        {
            string unavailable = ForgeEditorOperations.UnavailableReason;
            if (unavailable != null) throw new InvalidOperationException(unavailable);
            if (expectedRevision == null) throw new ArgumentNullException(nameof(expectedRevision));
            MultiplayerBudget.Evaluate(configuration, 0);
            BrickSettingsStore store = Store();
            if (store.Read(MultiplayerPrayersBrick.PackageId).json != expectedRevision)
                throw new InvalidOperationException("Saved multiplayer configuration changed after this draft loaded. Preserve your draft and reload before saving.");
            store.Save(MultiplayerPrayersBrick.PackageId, configuration);
            return store.Read(MultiplayerPrayersBrick.PackageId).json;
        }
    }
}
