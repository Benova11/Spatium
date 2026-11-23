using System;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// Powered explicit guidance's corrector tunables (flight-dynamics brief §A; until S4 T4 constants in
    /// <see cref="PoweredExplicitGuidance"/> — one home per number now, mapped from <c>FlightControlSettings</c>). Immutable, SI.
    /// </summary>
    public sealed class GuidanceTuning
    {
        /// <summary>For a save's reader (S6 gate-4 S4): a field the file lacks keeps this default.</summary>
        GuidanceTuning()
        {
        }

        public GuidanceTuning(double unconvergedTimeout, int maxGrowingCycles, int postIgnitionCycles, double convergenceTimeout)
        {
            if (!(unconvergedTimeout > 0)) throw new ArgumentOutOfRangeException(nameof(unconvergedTimeout));
            if (maxGrowingCycles < 1) throw new ArgumentOutOfRangeException(nameof(maxGrowingCycles));
            if (postIgnitionCycles < 0) throw new ArgumentOutOfRangeException(nameof(postIgnitionCycles));
            if (!(convergenceTimeout > 0)) throw new ArgumentOutOfRangeException(nameof(convergenceTimeout));
            UnconvergedTimeout = unconvergedTimeout;
            MaxGrowingCycles = maxGrowingCycles;
            PostIgnitionCycles = postIgnitionCycles;
            ConvergenceTimeout = convergenceTimeout;
        }

        /// <summary>
        /// Brief §A: Auto latches the free-radius mode after 5 s unconverged, or 10 cycles of growing t_go; 2 converged cycles are
        /// needed again after an ignition. The astrodynamics review: the program lets go (GuidanceDidNotConverge) when the solution
        /// has not converged 10 s after the hand-over or the last ignition. (Trigger (b), |λ̇|·t_go &gt; 0.5 rad, is dropped.)
        /// </summary>
        public static GuidanceTuning Default => new GuidanceTuning(5.0, 10, 2, 10.0);

        /// <summary>Auto's trigger (a): unconverged this long after starting afresh, s.</summary>
        public double UnconvergedTimeout { get; }

        /// <summary>Auto's guard: cycles of growing t_go before the free-radius mode.</summary>
        public int MaxGrowingCycles { get; }

        /// <summary>Converged cycles required again after an ignition.</summary>
        public int PostIgnitionCycles { get; }

        /// <summary>The ascent lets go (<see cref="ProgramOutcome.GuidanceDidNotConverge"/>) unconverged this long after the hand-over or an ignition, s.</summary>
        public double ConvergenceTimeout { get; }
    }
}
