// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;

namespace Geurts.GameForge.Multiplayer.Cooperative
{
    /// <summary>Fixed-memory main-thread RTT sample window; recording allocates nothing and percentile reads reuse scratch storage.</summary>
    /// <remarks>A future transport adapter supplies measured samples. This class neither sends pings nor infers packet loss.</remarks>
    public sealed class LatencyWindow
    {
        private readonly double[] _samples;
        private readonly double[] _scratch;
        private int _next;
        private int _count;
        private LatencySnapshot _snapshot;
        private bool _snapshotCurrent;
        private double _averageMilliseconds;
        private bool _averageCurrent;

        private int OldestIndex => _next < _count ? _samples.Length + _next - _count : _next - _count;

        /// <summary>Allocates a bounded window and reusable percentile scratch space.</summary>
        /// <param name="capacity">Number of retained samples, from 2 to 4096.</param>
        public LatencyWindow(int capacity = 256)
        {
            if (capacity < 2 || capacity > 4096) throw new ArgumentOutOfRangeException(nameof(capacity));
            _samples = new double[capacity]; _scratch = new double[capacity];
        }

        /// <summary>Records an actual nonnegative finite RTT sample, overwriting the oldest sample when full.</summary>
        /// <param name="milliseconds">Observed round-trip time in milliseconds, including any framework scheduling in that measurement.</param>
        public void Record(double milliseconds)
        {
            if (double.IsNaN(milliseconds) || double.IsInfinity(milliseconds) || milliseconds < 0 || milliseconds > 600000)
                throw new ArgumentOutOfRangeException(nameof(milliseconds));
            _samples[_next] = milliseconds; _next = (_next + 1) % _samples.Length;
            if (_count < _samples.Length) _count++;
            _snapshotCurrent = false;
            _averageCurrent = false;
        }

        /// <summary>Reads the mean RTT without calculating percentiles.</summary>
        /// <returns>The mean of retained samples, or <see cref="double.NaN"/> when no observation is available.</returns>
        public double ReadAverageMilliseconds()
        {
            if (_count == 0) return double.NaN;
            if (_averageCurrent) return _averageMilliseconds;

            double total = 0;
            int position = OldestIndex;
            for (int index = 0; index < _count; index++)
            {
                total += _samples[position];
                if (++position == _samples.Length) position = 0;
            }

            _averageMilliseconds = total / _count;
            _averageCurrent = true;
            return _averageMilliseconds;
        }

        /// <summary>Returns current nearest-rank percentiles, reusing the last result until the sample window changes.</summary>
        /// <returns>Current retained sample count, average, p95 RTT and p95 consecutive RTT variation.</returns>
        public LatencySnapshot Read()
        {
            if (_count == 0) return default;
            if (_snapshotCurrent) return _snapshot;

            // Visit retained observations from oldest to newest and sort their copy for the RTT percentile.
            int first = OldestIndex;
            int position = first;
            double total = 0;
            for (int i = 0; i < _count; i++)
            {
                double value = _samples[position];
                total += value;
                _scratch[i] = value;
                if (++position == _samples.Length) position = 0;
            }
            Array.Sort(_scratch, 0, _count);
            double p95 = _scratch[(int)Math.Ceiling(_count * .95d) - 1];

            // Compare consecutive values in chronological order, including the pair across the ring wrap.
            position = first;
            double previous = _samples[position];
            for (int i = 1; i < _count; i++)
            {
                if (++position == _samples.Length) position = 0;
                double current = _samples[position];
                _scratch[i - 1] = Math.Abs(current - previous);
                previous = current;
            }
            int variations = _count - 1;
            if (variations > 0) Array.Sort(_scratch, 0, variations);
            double variation = variations == 0 ? double.NaN : _scratch[(int)Math.Ceiling(variations * .95d) - 1];
            _averageMilliseconds = total / _count;
            _averageCurrent = true;
            _snapshot = new LatencySnapshot(_count, _averageMilliseconds, p95, variation);
            _snapshotCurrent = true;
            return _snapshot;
        }

        /// <summary>Forgets observations when a connection/session changes without reallocating storage.</summary>
        public void Clear()
        {
            _next = 0;
            _count = 0;
            _snapshotCurrent = false;
            _averageCurrent = false;
        }
    }

    /// <summary>Observed RTT statistics; no samples means unknown, and one sample cannot establish variation.</summary>
    public readonly struct LatencySnapshot
    {
        public int Count { get; }
        public bool HasSamples => Count > 0;
        public bool HasVariation => Count > 1;
        public double AverageMilliseconds => HasSamples ? _average : double.NaN;
        public double P95Milliseconds => HasSamples ? _p95 : double.NaN;
        public double P95VariationMilliseconds => HasVariation ? _variation : double.NaN;
        private readonly double _average, _p95, _variation;
        /// <summary>Captures the retained observation count and computed RTT statistics.</summary>
        /// <param name="count">Number of retained RTT observations.</param>
        /// <param name="average">Arithmetic mean in milliseconds.</param>
        /// <param name="p95">Nearest-rank 95th percentile RTT in milliseconds.</param>
        /// <param name="variation">Nearest-rank 95th percentile of consecutive RTT differences in milliseconds.</param>
        internal LatencySnapshot(int count, double average, double p95, double variation)
        { Count = count; _average = average; _p95 = p95; _variation = variation; }
    }
}
