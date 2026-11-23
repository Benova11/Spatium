namespace Spatium.Core.Simulation
{
    /// <summary>
    /// What the coordinator carries from one frame to the next outside the universe state (S6 T5; M6 brief §7 invariant 3): the fraction
    /// of a step in the accumulator, the step length last used, the interpolation alpha, and the stop-before-rails flag. A quicksave
    /// records it so a loaded flight fed the same frames takes the same steps; <see cref="None"/> (an empty accumulator, no pending stop)
    /// is what a fresh session and an autosave carry.
    /// </summary>
    public readonly struct CoordinatorCarry
    {
        public CoordinatorCarry(double accumulator, double stepLength, double interpolationAlpha, bool stepBeforeRails)
        {
            Accumulator = accumulator;
            StepLength = stepLength;
            InterpolationAlpha = interpolationAlpha;
            StepBeforeRails = stepBeforeRails;
        }

        /// <summary>An empty accumulator, no pending stop, the state drawn as is (alpha 1); the step length is the coordinator's own.</summary>
        public static CoordinatorCarry None => new CoordinatorCarry(0, double.NaN, 1, false);

        /// <summary>Warped time not yet stepped, s (under one step).</summary>
        public double Accumulator { get; }

        /// <summary>The step length the last fixed-step frame used, s; NaN to keep the coordinator's.</summary>
        public double StepLength { get; }

        public double InterpolationAlpha { get; }

        /// <summary>A rails jump stopped at a boundary that drops warp: the next frame takes fixed steps.</summary>
        public bool StepBeforeRails { get; }
    }

    /// <summary>The coordinator's frame-to-frame carry, read for a save and put back on a load (between frames only).</summary>
    public interface ISimulationCoordinatorCarry
    {
        CoordinatorCarry Carry { get; }

        void Resume(in CoordinatorCarry carry);
    }
}
