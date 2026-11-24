using System;
using System.Collections.Generic;

namespace Spatium.Diagnostics.Smoke
{
    /// <summary>One stretch's frame times (unscaled, s), and their mean and tail in milliseconds.</summary>
    public sealed class FrameTimes
    {
        readonly List<float> _samples = new List<float>(16384);

        public FrameTimes(string name)
        {
            Name = name;
        }

        public string Name { get; }

        public int Count => _samples.Count;

        public void Add(float seconds) => _samples.Add(seconds);

        public FrameStats Stats()
        {
            if (_samples.Count == 0)
            {
                return new FrameStats(0, double.NaN, double.NaN, double.NaN, double.NaN);
            }

            var sorted = new List<float>(_samples);
            sorted.Sort();
            double sum = 0;
            for (int i = 0; i < sorted.Count; i++)
            {
                sum += sorted[i];
            }

            return new FrameStats(sorted.Count, sum / sorted.Count * 1000.0, Percentile(sorted, 0.95) * 1000.0, Percentile(sorted, 0.99) * 1000.0,
                sorted[sorted.Count - 1] * 1000.0);
        }

        /// <summary>Nearest rank: the smallest sample with at least <paramref name="share"/> of the samples at or below it.</summary>
        static double Percentile(List<float> sorted, double share)
        {
            int rank = (int)Math.Ceiling(share * sorted.Count);
            return sorted[Math.Min(sorted.Count - 1, Math.Max(0, rank - 1))];
        }
    }

    /// <summary>A stretch's frame cost, ms.</summary>
    public readonly struct FrameStats
    {
        public FrameStats(int frames, double mean, double p95, double p99, double max)
        {
            Frames = frames;
            Mean = mean;
            P95 = p95;
            P99 = p99;
            Max = max;
        }

        public int Frames { get; }
        public double Mean { get; }
        public double P95 { get; }
        public double P99 { get; }
        public double Max { get; }
    }
}
