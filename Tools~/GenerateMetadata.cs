// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.IO;
using UnityEditor;

namespace Geurts.GameForge.MultiplayerPrayers.Validation
{
    /// <summary>Generates first-import package metadata through Unity using inert placeholders in an isolated fixture.</summary>
    public static class GenerateMetadata
    {
        /// <summary>Creates missing source metadata only, preserving all existing GUIDs and deleting only its fixture staging assets.</summary>
        public static void Run()
        {
            Generate("C:/Dev/MP");
            Generate("C:/Dev/MP/Integrations~/Steam");
        }
        private static void Generate(string source)
        {
            const string staging = "Assets/_Generated/MultiplayerMetadata";
            if (AssetDatabase.IsValidFolder(staging) || Directory.Exists(staging)) throw new InvalidOperationException("Metadata staging already exists; preserve it and inspect before retrying.");
            if (!AssetDatabase.IsValidFolder("Assets/_Generated")) AssetDatabase.CreateFolder("Assets", "_Generated");
            AssetDatabase.CreateFolder("Assets/_Generated", "MultiplayerMetadata");
            int assembly = 0;
            foreach (string path in Directory.GetFileSystemEntries(source, "*", SearchOption.AllDirectories))
            {
                string relative = path.Substring(source.Length + 1).Replace('\\', '/');
                if (relative.StartsWith(".", StringComparison.Ordinal) || relative.Contains("~") || relative.EndsWith(".meta", StringComparison.Ordinal)) continue;
                string destination = staging + "/" + relative;
                if (Directory.Exists(path)) Directory.CreateDirectory(destination);
                else
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(destination));
                    string extension = Path.GetExtension(path);
                    string placeholder = extension == ".asmdef" ? "{\"name\":\"Multiplayer.Metadata.Placeholder" + (++assembly) + "\"}" :
                        extension == ".cs" ? "// Inert metadata placeholder; no package code is executed.\r\n" :
                        extension == ".xml" ? "<linker />\r\n" : extension == ".json" ? "{}\r\n" : "Metadata generation placeholder.\r\n";
                    File.WriteAllText(destination, placeholder);
                }
            }
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            int written = 0;
            foreach (string metadata in Directory.GetFiles(staging, "*.meta", SearchOption.AllDirectories))
            {
                string relative = metadata.Substring(staging.Length + 1);
                string destination = Path.Combine(source, relative);
                if (!File.Exists(destination)) { File.Copy(metadata, destination); written++; }
            }
            if (!Path.GetFullPath(staging).StartsWith(Path.GetFullPath("Assets/_Generated") + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Metadata cleanup escaped its isolated staging root.");
            if (!AssetDatabase.DeleteAsset(staging)) throw new IOException("Unity could not remove its metadata staging assets.");
            File.WriteAllText("C:/Dev/MPTE/Metadata.json", "{\"generated\":" + written + ",\"method\":\"Unity AssetDatabase inert import\"}");
        }
    }
}
