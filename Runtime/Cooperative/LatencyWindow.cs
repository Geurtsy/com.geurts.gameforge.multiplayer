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
        }

        /// <summary>Computes nearest-rank percentiles on demand; an empty window returns explicitly unknown observations.</summary>
        /// <returns>Current retained sample count, average, p95 RTT and p95 consecutive RTT variation.</returns>
        public LatencySnapshot Read()
        {
            if (_count == 0) return default;
            int first = (_next - _count + _samples.Length) % _samples.Length;
            double total = 0;
            for (int i = 0; i < _count; i++) { double value = _samples[(first + i) % _samples.Length]; total += value; _scratch[i] = value; }
            Array.Sort(_scratch, 0, _count);
            double p95 = _scratch[(int)Math.Ceiling(_count * .95d) - 1];
            for (int i = 1; i < _count; i++)
                _scratch[i - 1] = Math.Abs(_samples[(first + i) % _samples.Length] - _samples[(first + i - 1) % _samples.Length]);
            int variations = _count - 1;
            if (variations > 0) Array.Sort(_scratch, 0, variations);
            double variation = variations == 0 ? double.NaN : _scratch[(int)Math.Ceiling(variations * .95d) - 1];
            return new LatencySnapshot(_count, total / _count, p95, variation);
        }

        /// <summary>Forgets observations when a connection/session changes without reallocating storage.</summary>
        public void Clear() { _next = 0; _count = 0; }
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
        internal LatencySnapshot(int count, double average, double p95, double variation)
        { Count = count; _average = average; _p95 = p95; _variation = variation; }
    }
}
