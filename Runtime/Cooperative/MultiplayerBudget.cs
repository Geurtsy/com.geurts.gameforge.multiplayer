// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;

namespace Geurts.GameForge.Multiplayer.Cooperative
{
    /// <summary>Read-only timing and recipient-cost estimates, deliberately separate from measured network performance.</summary>
    public readonly struct MultiplayerBudget
    {
        public double TickMilliseconds { get; }
        public double SnapshotMilliseconds { get; }
        public double InterpolationMilliseconds { get; }
        public double HostPayloadKilobitsPerSecond { get; }
        public bool PayloadAloneExceedsUploadBudget { get; }

        /// <summary>Computes timing and payload-only fan-out estimates from frozen valid defaults.</summary>
        private MultiplayerBudget(MultiplayerConfiguration configuration, double payloadBytesPerRemotePerSecond)
        {
            TickMilliseconds = 1000d / configuration.simulationTickRate;
            SnapshotMilliseconds = 1000d / configuration.snapshotRate;
            InterpolationMilliseconds = configuration.interpolationSnapshots * SnapshotMilliseconds;
            HostPayloadKilobitsPerSecond = payloadBytesPerRemotePerSecond * (configuration.maximumPlayers - 1) * 8d / 1000d;
            PayloadAloneExceedsUploadBudget = HostPayloadKilobitsPerSecond > configuration.hostUploadBudgetKilobitsPerSecond;
        }

        /// <summary>Calculates timing and worst-case equal-recipient payload fan-out without sending data or changing settings.</summary>
        /// <param name="configuration">Valid preparation settings; the hosting client's local path is excluded from upload fan-out.</param>
        /// <param name="payloadBytesPerRemotePerSecond">Estimated payload rate to each remote client, excluding headers, acknowledgements and retries.</param>
        /// <returns>Estimates only; a value below the upload budget cannot establish that measured total upload will pass.</returns>
        public static MultiplayerBudget Evaluate(MultiplayerConfiguration configuration, double payloadBytesPerRemotePerSecond)
        {
            if (configuration == null) throw new ArgumentNullException(nameof(configuration));
            string issue = configuration.ValidateSettings();
            if (issue.Length != 0) throw new ArgumentException(issue, nameof(configuration));
            if (double.IsNaN(payloadBytesPerRemotePerSecond) || double.IsInfinity(payloadBytesPerRemotePerSecond) || payloadBytesPerRemotePerSecond < 0 || payloadBytesPerRemotePerSecond > 1e12)
                throw new ArgumentOutOfRangeException(nameof(payloadBytesPerRemotePerSecond), "Use a finite payload estimate from 0 to 1e12 bytes per second.");
            return new MultiplayerBudget(configuration, payloadBytesPerRemotePerSecond);
        }
    }
}
