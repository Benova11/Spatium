using UnityEngine;

namespace Spatium.Gameplay.Sea
{
    /// <summary>
    /// The sea's waves (presentation only — Core's sea is the reference sphere): one swell and a wind sea sampled from the
    /// Pierson–Moskowitz spectrum S(ω) = α g²/ω⁵ · exp(−1.25 (ω_p/ω)⁴), ω_p = 0.877 g/U, each wave A = √(2 S(ω) Δω), deep-water
    /// dispersion ω² = g k, directions spread about the wind by a seeded hash (no engine random), every wave vector rounded to a whole
    /// number of cycles across the pattern tile. The shaders (Ocean/OceanWaves.hlsl) evaluate the same Gerstner sum from the arrays
    /// written here; <see cref="Sample"/> evaluates it on the CPU for the floating capsule. Phases ω·t are kept in double and wrapped
    /// to 2π each frame (a float time would jitter the short waves after a day of mission time). Allocation-free after construction.
    /// </summary>
    public sealed class OceanWaves
    {
        public const int MaxWaves = 16;
        const double G = 9.80665;

        readonly double[] _omega = new double[MaxWaves];
        readonly double[] _phase0 = new double[MaxWaves];
        readonly float[] _phase = new float[MaxWaves];

        public OceanWaves(OceanSettings settings)
        {
            Count = settings.WaveCount;
            VertexCount = settings.VertexWaves;
            TilePeriod = settings.TilePeriod;
            CapillarySlope = settings.CapillarySlope;
            WaveA = new Vector4[MaxWaves];
            WaveB = new Vector4[MaxWaves];

            double peakOmega = 0.877 * G / System.Math.Max(0.5, settings.WindSpeed);
            double peakLength = 2.0 * System.Math.PI * G / (peakOmega * peakOmega);
            int wind = Count - 1;
            // The wind sea from 2.5 λp down to λp/14, log-spaced (longest first: the vertex stage takes the first ones).
            double longest = 2.5 * peakLength, shortest = peakLength / 14.0;
            double steepnessEach = settings.Steepness / Count;
            Set(0, settings.SwellWavelength, settings.SwellAmplitude, settings.SwellDirection, steepnessEach, settings);
            for (int i = 0; i < wind; i++)
            {
                double f = wind > 1 ? i / (double)(wind - 1) : 0.0;
                double length = longest * System.Math.Pow(shortest / longest, f);
                double k = 2.0 * System.Math.PI / length;
                double omega = System.Math.Sqrt(G * k);
                // The band this wave stands for: half-way (in log) to its neighbours.
                double ratio = System.Math.Pow(longest / shortest, 0.5 / System.Math.Max(1, wind - 1));
                double dOmega = omega * (System.Math.Sqrt(ratio) - 1.0 / System.Math.Sqrt(ratio));
                double s = 0.0081 * G * G / System.Math.Pow(omega, 5) * System.Math.Exp(-1.25 * System.Math.Pow(peakOmega / omega, 4));
                double amplitude = System.Math.Sqrt(2.0 * s * dOmega);
                double direction = settings.WindDirection + settings.Spread * (2.0 * Hash(settings.Seed, i, 1) - 1.0);
                Set(i + 1, length, amplitude, direction, steepnessEach, settings);
            }
        }

        /// <summary>Waves in the sum, and how many of them (the longest) the vertex stage moves.</summary>
        public int Count { get; }

        public int VertexCount { get; }

        public float TilePeriod { get; }

        public float CapillarySlope { get; }

        /// <summary>Per wave: (direction east, direction north, k, amplitude) — the shaders' _SpatiumOceanWaveA.</summary>
        public Vector4[] WaveA { get; }

        /// <summary>Per wave: (phase, steepness Q·k·A, wavelength, 0) — the shaders' _SpatiumOceanWaveB; phases set by <see cref="Advance"/>.</summary>
        public Vector4[] WaveB { get; }

        /// <summary>Sets every wave's phase for simulation time <paramref name="time"/> (s).</summary>
        public void Advance(double time)
        {
            for (int i = 0; i < Count; i++)
            {
                double phase = (_omega[i] * time + _phase0[i]) % (2.0 * System.Math.PI);
                _phase[i] = (float)phase;
                Vector4 b = WaveB[i];
                b.x = _phase[i];
                WaveB[i] = b;
            }
        }

        /// <summary>
        /// The surface at pattern point (east, north, m) as a body of <paramref name="size"/> (m) feels it: its mean height (m) and slope
        /// (d/d east, d/d north), waves shorter than the filter times the size counting only in part. Uses the phases of the last
        /// <see cref="Advance"/>.
        /// </summary>
        public void Sample(Vector2 p, float size, float filter, out float height, out Vector2 slope)
        {
            height = 0f;
            slope = Vector2.zero;
            for (int i = 0; i < Count; i++)
            {
                Vector4 a = WaveA[i];
                float length = WaveB[i].z;
                float weight = Mathf.Clamp01(length / Mathf.Max(0.01f, filter * size) - 0.5f);
                float theta = a.z * (a.x * p.x + a.y * p.y) - _phase[i];
                height += weight * a.w * Mathf.Sin(theta);
                slope += new Vector2(a.x, a.y) * (weight * a.z * a.w * Mathf.Cos(theta));
            }
        }

        void Set(int i, double length, double amplitude, double directionDegrees, double steepness, OceanSettings settings)
        {
            double angle = directionDegrees * System.Math.PI / 180.0;
            double period = settings.TilePeriod;
            // A whole number of cycles across the tile in east and north: the wave vector on the tile's lattice.
            double k = 2.0 * System.Math.PI / length;
            double ke = System.Math.Round(k * System.Math.Cos(angle) * period / (2.0 * System.Math.PI)) * 2.0 * System.Math.PI / period;
            double kn = System.Math.Round(k * System.Math.Sin(angle) * period / (2.0 * System.Math.PI)) * 2.0 * System.Math.PI / period;
            double kk = System.Math.Max(1e-9, System.Math.Sqrt(ke * ke + kn * kn));
            _omega[i] = System.Math.Sqrt(G * kk);
            _phase0[i] = 2.0 * System.Math.PI * Hash(settings.Seed, i, 2);
            float q = (float)System.Math.Min(steepness, 0.9);
            WaveA[i] = new Vector4((float)(ke / kk), (float)(kn / kk), (float)kk, (float)amplitude);
            WaveB[i] = new Vector4(0f, q, (float)(2.0 * System.Math.PI / kk), 0f);
        }

        /// <summary>A deterministic number in [0, 1) from the seed, the wave and a salt (integer hash; no engine random).</summary>
        static double Hash(int seed, int index, int salt)
        {
            uint h = (uint)seed * 747796405u + (uint)index * 2891336453u + (uint)salt * 362437u;
            h ^= h >> 16;
            h *= 2246822519u;
            h ^= h >> 13;
            h *= 3266489917u;
            h ^= h >> 16;
            return h / 4294967296.0;
        }
    }
}
