// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using Geurts.GameForge.Multiplayer.FishNet;
using UnityEditor;

namespace Geurts.GameForge.Multiplayer.Editor
{
    /// <summary>Releases native dependents before managed callbacks are discarded during an Editor reload.</summary>
    [InitializeOnLoad]
    internal static class MultiplayerEditorLifetime
    {
        /// <summary>Hooks only cleanup; importing or opening an Editor never activates Steam.</summary>
        static MultiplayerEditorLifetime()
        {
            AssemblyReloadEvents.beforeAssemblyReload += MultiplayerSteamSession.StopOwnedSession;
            EditorApplication.playModeStateChanged += state =>
            { if (state == PlayModeStateChange.ExitingPlayMode) MultiplayerSteamSession.StopOwnedSession(); };
        }
    }
}
