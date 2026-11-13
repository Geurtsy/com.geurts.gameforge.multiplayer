// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using Geurts.GameForge.God;
using Sirenix.OdinInspector;
using UnityEngine;

namespace Geurts.GameForge.Multiplayer
{
    /// <summary>God-managed launch defaults; native activation is explicit and never changes while a session is running.</summary>
    [Serializable]
    public sealed class MultiplayerSettings : IValidatedBrickSettings
    {
        [ForgeSection("Cooperative"), BoxGroup("Cooperative/Defaults", false), Tooltip("Optional small-party co-op timing, capacity and review budgets. General networking still supports up to 64 players.")]
        public Cooperative.MultiplayerConfiguration cooperative = new Cooperative.MultiplayerConfiguration();
        [ForgeSection("Connection"), BoxGroup("Connection/Defaults", false), Tooltip("Resources key of the authored inactive local/Steam manager templates. No extension or Resources prefix.")]
        public string configurationResource = "GeurtsGameForge/MultiplayerNetwork";
        [ForgeSection("Connection"), BoxGroup("Connection/Defaults", false), Tooltip("Explicit native Steam networking. Keep off for AppID-free local development.")]
        public bool steamNetworking;
        [ForgeSection("Connection"), BoxGroup("Connection/Defaults", false), Tooltip("Matching Steam AppID required only when native networking is enabled.")]
        public uint steamAppId;
        [ForgeSection("Connection"), BoxGroup("Connection/Defaults", false), Tooltip("UDP listener port for the local development transport.")]
        public int localPort = 27862;
        [ForgeSection("Connection"), BoxGroup("Connection/Defaults", false), Tooltip("IPv4 host bind address. Keep 127.0.0.1 for one-PC testing; explicitly select 0.0.0.0 or a local interface for LAN hosting.")]
        public string localServerAddress = "127.0.0.1";

        /// <summary>Checks explicit values without repairing saved data or starting native services.</summary>
        public string Validate()
        {
            if (string.IsNullOrWhiteSpace(configurationResource) || configurationResource.Length > 160 || configurationResource.Contains("..") ||
                configurationResource.Contains("\\") || configurationResource.StartsWith("/") || configurationResource.EndsWith(".asset", StringComparison.OrdinalIgnoreCase))
                return "Select a bounded Resources key for the inactive Multiplayer templates.";
            if (localPort < 1 || localPort > 65535) return "Choose a local UDP port between 1 and 65535.";
            if (!System.Net.IPAddress.TryParse(localServerAddress, out var address) || address.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork)
                return "Choose an IPv4 local server bind address.";
            if (steamNetworking && steamAppId == 0) return "Configure the matching Steam AppID before enabling native networking.";
            return cooperative == null ? "Assign cooperative defaults." : cooperative.ValidateSettings();
        }

        /// <summary>Admits the same validated values through God's persisted settings contract.</summary>
        public string ValidateSettings() => Validate();

        /// <summary>Returns an independent launch snapshot so changing an Editor draft cannot retarget a live session.</summary>
        public MultiplayerSettings Copy() => JsonUtility.FromJson<MultiplayerSettings>(JsonUtility.ToJson(this));
    }
}
