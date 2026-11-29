using System;
using System.Collections.Generic;
using Spatium.Core.Flight;
using Spatium.Core.Math;

namespace Spatium.Core.Proving
{
    /// <summary>
    /// The trim search's tunables (immutable, SI; one home, the engine side maps its own values in when it uses its own): the program a trim
    /// starts from (<see cref="Template"/>: the shipping ascent program — its hand-over, limits, guidance tuning — whose open loop, target altitude
    /// and azimuth the trim replaces), the grid of open-loop settings flown (pitch-over speed × kick × max-Q limit), the seed's pitch-over and
    /// max-Q (its kick is <see cref="AscentKick.Fitted"/>), what counts as a weak stage in a refusal, how many flights run at once and each
    /// flight's time limit. The grid is the autopilot spike's (2026-11-28): pitch-over {15, 35, 75} m/s × 13 kicks 0.5–18° × {40, 55} kPa,
    /// 78 flights, which flew all 25 of its 49 designs that can fly.
    /// </summary>
    public sealed class AscentTrimSettings
    {
        public AscentTrimSettings(AscentParameters template, IReadOnlyList<double> pitchOverSpeeds, IReadOnlyList<double> kicks, IReadOnlyList<double> dynamicPressureLimits,
            double seedPitchOverSpeed, double seedDynamicPressureLimit, double weakStageThrustToWeight, int parallelism, double timeLimit)
        {
            Template = template ?? throw new ArgumentNullException(nameof(template));
            if (pitchOverSpeeds == null || pitchOverSpeeds.Count == 0) throw new ArgumentException("A trim flies at least one pitch-over speed.", nameof(pitchOverSpeeds));
            if (kicks == null || kicks.Count == 0) throw new ArgumentException("A trim flies at least one kick.", nameof(kicks));
            if (dynamicPressureLimits == null || dynamicPressureLimits.Count == 0) throw new ArgumentException("A trim flies at least one max-Q limit.", nameof(dynamicPressureLimits));
            if (parallelism < 1) throw new ArgumentOutOfRangeException(nameof(parallelism));
            if (!(timeLimit > 0)) throw new ArgumentOutOfRangeException(nameof(timeLimit));
            PitchOverSpeeds = Copy(pitchOverSpeeds);
            Kicks = Copy(kicks);
            DynamicPressureLimits = Copy(dynamicPressureLimits);
            SeedPitchOverSpeed = seedPitchOverSpeed;
            SeedDynamicPressureLimit = seedDynamicPressureLimit;
            WeakStageThrustToWeight = weakStageThrustToWeight;
            Parallelism = parallelism;
            TimeLimit = timeLimit;
        }

        /// <summary>The spike's grid and seed over <paramref name="template"/>, <paramref name="parallelism"/> flights at once.</summary>
        public static AscentTrimSettings Default(AscentParameters template, int parallelism) => new AscentTrimSettings(template,
            new[] { 15.0, 35.0, 75.0 },
            Degrees(0.5, 1, 2, 3, 4, 5, 6, 7, 8.5, 10, 12, 15, 18),
            new[] { 40000.0, 55000.0 },
            35.0, 40000.0, 1.0, parallelism, AscentFlight.DefaultTimeLimit);

        /// <summary>The program every candidate is a variant of.</summary>
        public AscentParameters Template { get; }

        /// <summary>The grid's pitch-over speeds (air-relative), m/s.</summary>
        public IReadOnlyList<double> PitchOverSpeeds { get; }

        /// <summary>The grid's kicks, rad.</summary>
        public IReadOnlyList<double> Kicks { get; }

        /// <summary>The grid's max-Q bucket limits, Pa.</summary>
        public IReadOnlyList<double> DynamicPressureLimits { get; }

        /// <summary>The seed candidate's pitch-over speed, m/s, and …</summary>
        public double SeedPitchOverSpeed { get; }

        /// <summary>… max-Q limit, Pa (the conditions the fitted kick was fitted at).</summary>
        public double SeedDynamicPressureLimit { get; }

        /// <summary>
        /// A design that cannot fly is refused for a weak upper stage when its weakest stage after the first lights at a thrust-to-weight
        /// (vacuum, g₀) under this: it cannot hold itself up after staging, so it falls back while it burns (1: the stage's thrust equals its weight).
        /// </summary>
        public double WeakStageThrustToWeight { get; }

        /// <summary>Flights run at once (worker threads). The result never depends on it.</summary>
        public int Parallelism { get; }

        /// <summary>Each flight's time limit, s.</summary>
        public double TimeLimit { get; }

        static double[] Degrees(params double[] degrees)
        {
            var radians = new double[degrees.Length];
            for (int i = 0; i < degrees.Length; i++)
            {
                radians[i] = degrees[i] * MathD.DegreesToRadians;
            }

            return radians;
        }

        static double[] Copy(IReadOnlyList<double> values)
        {
            var copy = new double[values.Count];
            for (int i = 0; i < copy.Length; i++)
            {
                copy[i] = values[i];
            }

            return copy;
        }
    }
}
