// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.IO;
using Geurts.GameForge.God;
using Geurts.GameForge.God.Editor;
using UnityEngine;

namespace Geurts.GameForge.Multiplayer.Editor
{
    /// <summary>Provides one passive settings and explicit save path for the Multiplayer window and project setup APIs.</summary>
    public static class MultiplayerPreparation
    {
        public static BrickSettingsStore Store => new BrickSettingsStore(Path.Combine(Application.dataPath, "../ProjectSettings/GeurtsGameForge"));
        /// <summary>Reads this owner's exact payload, retaining malformed or unsupported saved data for inspection.</summary>
        public static string ReadJson() => Store.Read(MultiplayerBrick.PackageId).json;
        /// <summary>Loads independent God-managed launch defaults without activating a transport.</summary>
        public static MultiplayerSettings Load() => Store.Load<MultiplayerSettings>(MultiplayerBrick.PackageId);
        /// <summary>Validates a concrete draft against its reviewed baseline and saves only this module for the next launch.</summary>
        public static void Save(MultiplayerSettings draft, string expectedJson)
        {
            string busy = ForgeEditorOperations.MutationReason(MultiplayerBrick.PackageId);
            if (busy != null) throw new InvalidOperationException(busy);
            if (draft == null || draft.Validate().Length > 0) throw new InvalidOperationException(draft?.Validate() ?? "Load a settings draft first.");
            Load();
            if (ReadJson() != expectedJson) throw new InvalidOperationException("Saved Multiplayer settings changed. Reload and review the current draft before saving.");
            Store.Save(MultiplayerBrick.PackageId, draft);
        }
    }
}
