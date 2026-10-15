// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections;
using System.IO;
using Geurts.GameForge.God;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Geurts.GameForge.MultiplayerPrayers.Validation
{
    /// <summary>Private Windows-player checks for the preparation foundation; no transport or native Steam is activated.</summary>
    public sealed class PlayerPreparationProbe : MonoBehaviour
    {
        private IEnumerator Start()
        {
            yield return null;
            var result = new ProbeResult { unityVersion = Application.unityVersion, scope = "Windows x64 Mono preparation only; no networking or native Steam" };
            try
            {
                if (BrickHost.Current == null || !BrickHost.Current.TryGet<MultiplayerPreparationService>(out var service)) throw new InvalidOperationException("God did not discover the preparation service in the stripped player.");
                result.checks++;
                if (service.CopyConfiguration().maximumPlayers != 8) throw new InvalidOperationException("Unexpected fresh configuration.");
                result.checks++;
                if (service.Review(4000).HostPayloadKilobitsPerSecond != 224) throw new InvalidOperationException("Unexpected upload fan-out estimate.");
                result.checks++;
                var window = new LatencyWindow(3); window.Record(1000); window.Record(10); window.Record(20); window.Record(30);
                if (window.Read().AverageMilliseconds != 20 || window.Read().P95VariationMilliseconds != 10) throw new InvalidOperationException("RTT window did not retain chronological samples.");
                result.checks++;
                window.Clear(); if (window.Read().HasSamples) throw new InvalidOperationException("Cleared RTT is not unknown."); result.checks++;
                Scene bootstrap = SceneManager.GetSceneByName("SCN_BigBang");
                if (!bootstrap.isLoaded) throw new InvalidOperationException("Bootstrap was not retained."); result.checks++;
                result.success = true;
            }
            catch (Exception error) { result.error = error.ToString(); }
            string[] args = Environment.GetCommandLineArgs(); string output = null;
            for (int i = 0; i < args.Length - 1; i++) if (args[i] == "--preparation-result") output = args[i + 1];
            if (output == null) { Application.Quit(2); yield break; }
            File.WriteAllText(output, JsonUtility.ToJson(result, true)); Application.Quit(result.success ? 0 : 1);
        }
        [Serializable] private sealed class ProbeResult { public bool success; public int checks; public string unityVersion, scope, error; }
    }
}
