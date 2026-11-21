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
        public BrakingGuidanceSettings(double convergenceTolerance, int convergedCycles, int solveCycles, double freezeTime, double trimUntil, double trimRate,
            int divergedCycles, GuidanceTuning tuning)
        {
            if (!(convergenceTolerance > 0)) throw new ArgumentOutOfRangeException(nameof(convergenceTolerance));
            if (convergedCycles < 1) throw new ArgumentOutOfRangeException(nameof(convergedCycles));
            if (solveCycles < convergedCycles) throw new ArgumentOutOfRangeException(nameof(solveCycles));
            if (!(freezeTime >= 0)) throw new ArgumentOutOfRangeException(nameof(freezeTime));
            if (!(trimUntil >= freezeTime)) throw new ArgumentOutOfRangeException(nameof(trimUntil));
            if (!(trimRate > 0)) throw new ArgumentOutOfRangeException(nameof(trimRate));
            if (divergedCycles < 1) throw new ArgumentOutOfRangeException(nameof(divergedCycles));
            Tuning = tuning ?? throw new ArgumentNullException(nameof(tuning));
            ConvergenceTolerance = convergenceTolerance;
            ConvergedCycles = convergedCycles;
            SolveCycles = solveCycles;
            FreezeTime = freezeTime;
            TrimUntil = trimUntil;
            TrimRate = trimRate;
            DivergedCycles = divergedCycles;
        }

        /// <summary>
        /// The design values: UPFG's convergence test (brief §A: 1 %, 3 cycles), 20 cycles to converge at one state, the steering
        /// frozen for the last 10 s, the throttle trimmed until 30 s before the gate at up to 5 % per second (Apollo flew its braking
        /// phase at a fixed throttle and left the dispersions to the approach: the trim only absorbs PDI-timing and model error); a
        /// solution non-finite or with a negative time-to-go for 10 cycles in a row (0.2 s at 50 Hz) gives up; the corrector's
        /// tuning is the ascent's (<see cref="GuidanceTuning.Default"/>).
        /// </summary>
        public static BrakingGuidanceSettings Default => new BrakingGuidanceSettings(0.01, 3, 20, 10.0, 30.0, 0.05, 10, GuidanceTuning.Default);

        public double ConvergenceTolerance { get; }

        public int ConvergedCycles { get; }

        public int SolveCycles { get; }

        /// <summary>t_go below which the steering and throttle are held (UPFG terminal freeze), s.</summary>
        public double FreezeTime { get; }

        /// <summary>t_go below which the throttle trim stops, s.</summary>
        public double TrimUntil { get; }

        /// <summary>The trim's largest throttle change per second (fraction of full).</summary>
        public double TrimRate { get; }

        /// <summary>
        /// BRAKING lets go (<see cref="ProgramOutcome.SiteUnreachable"/>) after this many cycles in a row whose solution has a
        /// non-finite or negative time-to-go: the gate is behind or the corrector diverged.
        /// </summary>
        public int DivergedCycles { get; }

        /// <summary>The corrector's tuning (unconverged timeout, growing-cycle latch, post-ignition cycles).</summary>
        public GuidanceTuning Tuning { get; }
    }
}
