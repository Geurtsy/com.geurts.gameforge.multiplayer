// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using Geurts.GameForge.God;
using Sirenix.OdinInspector;
using UnityEngine;

namespace Geurts.GameForge.MultiplayerPrayers
{
    /// <summary>Reviewable co-op preparation defaults; these values do not configure or start a transport.</summary>
    [Serializable]
    public sealed class MultiplayerConfiguration : IValidatedBrickSettings
    {
        [HideInInspector, Tooltip("Supported saved configuration schema; other versions are rejected without resetting data.")]
        public int schemaVersion = 1;
        [ForgeSection("Session"), BoxGroup("Session/Values", false), Range(2, 8), Tooltip("Total players including the hosting player's local client. The first target is 2–8 player co-op.")]
        public int maximumPlayers = 8;
        [ForgeSection("Timing"), BoxGroup("Timing/Values", false), MinValue(10), MaxValue(120), Tooltip("Provisional FishNet simulation ticks per second. Apply and verify in the future transport adapter; this package reviews the budget only.")]
        public int simulationTickRate = 60;
        [ForgeSection("Timing"), BoxGroup("Timing/Values", false), MinValue(1), MaxValue(120), Tooltip("Planned gameplay snapshots per second, independently of simulation ticks. Must divide the tick rate for this initial budget model.")]
        public int snapshotRate = 30;
        [ForgeSection("Timing"), BoxGroup("Timing/Values", false), MinValue(0), MaxValue(4), Tooltip("Planned remote interpolation buffer in snapshot intervals. More buffering adds presentation delay; zero may expose jitter. Does not change FishNet smoothing.")]
        public int interpolationSnapshots = 1;
        [ForgeSection("Review budgets"), BoxGroup("Review budgets/Values", false), MinValue(1), MaxValue(2000), Tooltip("Provisional p95 application RTT target in milliseconds; not a measured result or universal Internet guarantee.")]
        public int targetP95RttMilliseconds = 100;
        [ForgeSection("Review budgets"), BoxGroup("Review budgets/Values", false), MinValue(0), MaxValue(1000), Tooltip("Provisional p95 absolute change between consecutive RTT samples. This is not one-way packet jitter.")]
        public int targetP95RttVariationMilliseconds = 20;
        [ForgeSection("Review budgets"), BoxGroup("Review budgets/Values", false), MinValue(0), MaxValue(100), Tooltip("Planned packet-loss test threshold in percent. RTT samples cannot measure loss; use actual transport counters.")]
        public float packetLossBudgetPercent = 2f;
        [ForgeSection("Review budgets"), BoxGroup("Review budgets/Values", false), MinValue(64), MaxValue(1200), Tooltip("Application message review threshold in bytes before FishNet/Steam headers. Not a transport MTU or enforced send limit.")]
        public int applicationMessageBudgetBytes = 1000;
        [ForgeSection("Review budgets"), BoxGroup("Review budgets/Values", false), MinValue(1), Tooltip("Provisional total host upload budget in decimal kilobits per second, including eventual transport overhead and all remote recipients.")]
        public int hostUploadBudgetKilobitsPerSecond = 512;
        [ForgeSection("Review budgets"), BoxGroup("Review budgets/Values", false), MinValue(1), MaxValue(1000), Tooltip("Planned reliable-send queue-age budget in milliseconds. No queue is created, monitored or capped by this preparation package.")]
        public int reliableQueueAgeBudgetMilliseconds = 50;

        /// <summary>Checks the supported schema and all values without repairing or persisting configuration.</summary>
        /// <returns>An actionable error, or an empty string when the preparation configuration is valid.</returns>
        public string ValidateSettings()
        {
            if (schemaVersion != 1) return "Unsupported multiplayer configuration schema. Preserve the saved file and use its owning compatible version.";
            if (maximumPlayers < 2 || maximumPlayers > 8) return "Maximum players must be 2–8, including the host's local client.";
            if (simulationTickRate < 10 || simulationTickRate > 120) return "Simulation tick rate must be 10–120 Hz.";
            if (snapshotRate < 1 || snapshotRate > simulationTickRate || simulationTickRate % snapshotRate != 0)
                return "Snapshot rate must be positive, no greater than tick rate, and divide tick rate exactly.";
            if (interpolationSnapshots < 0 || interpolationSnapshots > 4) return "Interpolation must be 0–4 snapshot intervals.";
            if (targetP95RttMilliseconds < 1 || targetP95RttMilliseconds > 2000) return "RTT review target must be 1–2000 milliseconds.";
            if (targetP95RttVariationMilliseconds < 0 || targetP95RttVariationMilliseconds > 1000) return "RTT variation review target must be 0–1000 milliseconds.";
            if (float.IsNaN(packetLossBudgetPercent) || float.IsInfinity(packetLossBudgetPercent) || packetLossBudgetPercent < 0 || packetLossBudgetPercent > 100)
                return "Packet-loss review budget must be a finite percentage from 0 to 100.";
            if (applicationMessageBudgetBytes < 64 || applicationMessageBudgetBytes > 1200) return "Application message review budget must be 64–1200 bytes; reserve transport header space separately.";
            if (hostUploadBudgetKilobitsPerSecond < 1) return "Host upload review budget must be positive.";
            if (reliableQueueAgeBudgetMilliseconds < 1 || reliableQueueAgeBudgetMilliseconds > 1000) return "Reliable queue-age review budget must be 1–1000 milliseconds.";
            return "";
        }
    }
}
