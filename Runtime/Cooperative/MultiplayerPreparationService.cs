// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using UnityEngine;

namespace Geurts.GameForge.Multiplayer.Cooperative
{
    /// <summary>God-owned, offline preparation service exposing frozen launch defaults and budget review without creating a network session.</summary>
    public sealed class MultiplayerPreparationService : IDisposable
    {
        private readonly string _configurationJson;
        private bool _disposed;

        /// <summary>Freezes validated settings; callers cannot change launch defaults through a retained mutable reference.</summary>
        /// <param name="configuration">The settings loaded by God's owning per-brick store.</param>
        public MultiplayerPreparationService(MultiplayerConfiguration configuration)
        {
            MultiplayerBudget.Evaluate(configuration, 0);
            _configurationJson = JsonUtility.ToJson(configuration);
        }

        /// <summary>Returns a caller-owned copy of the launch settings without reading storage or acquiring a transport.</summary>
        /// <returns>A new mutable configuration copy.</returns>
        public MultiplayerConfiguration CopyConfiguration()
        { RequireActive(); return JsonUtility.FromJson<MultiplayerConfiguration>(_configurationJson); }

        /// <summary>Evaluates a payload estimate using this lifecycle's frozen settings.</summary>
        /// <param name="payloadBytesPerRemotePerSecond">Estimated payload bytes sent to each remote client per second.</param>
        /// <returns>Budget estimates; no measurements or connection success are implied.</returns>
        public MultiplayerBudget Review(double payloadBytesPerRemotePerSecond)
        { RequireActive(); return MultiplayerBudget.Evaluate(CopyConfiguration(), payloadBytesPerRemotePerSecond); }

        /// <summary>Invalidates this service on God disable/stop; repeated cleanup is safe.</summary>
        public void Dispose() { _disposed = true; }
        /// <summary>Rejects access after the owning Multiplayer lifecycle has stopped.</summary>
        private void RequireActive() { if (_disposed) throw new ObjectDisposedException(nameof(MultiplayerPreparationService)); }
    }
}
