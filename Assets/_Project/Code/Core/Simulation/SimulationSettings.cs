using System;

namespace Spatium.Core.Simulation
{
    /// <summary>
    /// The loop's tunables (one home per number). The engine side maps a settings asset into this; <see cref="Default"/>
    /// holds the design values.
    /// </summary>
    public sealed class SimulationSettings
    {
        public SimulationSettings(double fixedStep, int maxStepsPerFrame, double maxPhysicsWarpRate, double maxWarpRate)
        {
            if (fixedStep <= 0) throw new ArgumentOutOfRangeException(nameof(fixedStep));
            if (maxStepsPerFrame < 1) throw new ArgumentOutOfRangeException(nameof(maxStepsPerFrame));
            if (maxPhysicsWarpRate < 1) throw new ArgumentOutOfRangeException(nameof(maxPhysicsWarpRate));
            if (maxWarpRate < maxPhysicsWarpRate) throw new ArgumentOutOfRangeException(nameof(maxWarpRate));
            FixedStep = fixedStep;
            MaxStepsPerFrame = maxStepsPerFrame;
            MaxPhysicsWarpRate = maxPhysicsWarpRate;
            MaxWarpRate = maxWarpRate;
        }

        /// <summary>The design values: 0.02 s step, 12 steps per frame, physics warp ×4, warp up to ×100,000.</summary>
        public static SimulationSettings Default => new SimulationSettings(0.02, 12, 4, 100000);

        /// <summary>The fixed integration step, s.</summary>
        public double FixedStep { get; }

        /// <summary>The most fixed steps (or rails jumps) one frame may take; time beyond it is dropped, never queued.</summary>
        public int MaxStepsPerFrame { get; }

        /// <summary>The highest warp rate while any vehicle is off rails (physics warp: more fixed steps per frame).</summary>
        public double MaxPhysicsWarpRate { get; }

        /// <summary>The highest warp rate the clock accepts at all (on-rails warp).</summary>
        public double MaxWarpRate { get; }
    }
}
