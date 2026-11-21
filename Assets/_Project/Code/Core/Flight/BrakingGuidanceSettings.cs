using System;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// BRAKING's guidance tunables (<see cref="BrakingGuidance"/>; immutable, SI): the corrector's convergence test (|Δt_go|/t_go
    /// under <see cref="ConvergenceTolerance"/> for <see cref="ConvergedCycles"/> cycles, at most <see cref="SolveCycles"/> cycles to
    /// converge a solution at one state), the terminal freeze (<see cref="FreezeTime"/>), and the downrange throttle trim: active while
    /// t_go is over <see cref="TrimUntil"/>, moving at most <see cref="TrimRate"/> of full throttle per second.
    /// </summary>
    public sealed class BrakingGuidanceSettings
    {
        public BrakingGuidanceSettings(double convergenceTolerance, int convergedCycles, int solveCycles, double freezeTime, double trimUntil, double trimRate)
        {
            if (!(convergenceTolerance > 0)) throw new ArgumentOutOfRangeException(nameof(convergenceTolerance));
            if (convergedCycles < 1) throw new ArgumentOutOfRangeException(nameof(convergedCycles));
            if (solveCycles < convergedCycles) throw new ArgumentOutOfRangeException(nameof(solveCycles));
            if (!(freezeTime >= 0)) throw new ArgumentOutOfRangeException(nameof(freezeTime));
            if (!(trimUntil >= freezeTime)) throw new ArgumentOutOfRangeException(nameof(trimUntil));
            if (!(trimRate > 0)) throw new ArgumentOutOfRangeException(nameof(trimRate));
            ConvergenceTolerance = convergenceTolerance;
            ConvergedCycles = convergedCycles;
            SolveCycles = solveCycles;
            FreezeTime = freezeTime;
            TrimUntil = trimUntil;
            TrimRate = trimRate;
        }

        /// <summary>
        /// The design values: UPFG's convergence test (brief §A: 1 %, 3 cycles), 20 cycles to converge at one state, the steering
        /// frozen for the last 10 s, the throttle trimmed until 30 s before the gate at up to 5 % per second (Apollo flew its braking
        /// phase at a fixed throttle and left the dispersions to the approach: the trim only absorbs PDI-timing and model error).
        /// </summary>
        public static BrakingGuidanceSettings Default => new BrakingGuidanceSettings(0.01, 3, 20, 10.0, 30.0, 0.05);

        public double ConvergenceTolerance { get; }

        public int ConvergedCycles { get; }

        public int SolveCycles { get; }

        /// <summary>t_go below which the steering and throttle are held (UPFG terminal freeze), s.</summary>
        public double FreezeTime { get; }

        /// <summary>t_go below which the throttle trim stops, s.</summary>
        public double TrimUntil { get; }

        /// <summary>The trim's largest throttle change per second (fraction of full).</summary>
        public double TrimRate { get; }
    }
}
