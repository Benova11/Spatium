using System;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// The staging rules' tunables (UX return-and-entry §3, M5 flight-dynamics brief §A; one home per number — the engine side maps
    /// them from <c>FlightControlSettings</c>, the release thrust-to-weight from the same field the ascent's clamp release uses; SI).
    /// </summary>
    public sealed class StagingSettings
    {
        public StagingSettings(double minimumLockout, double spoolMargin, double confirmWindow, double firingPropellantFraction, double releaseThrustToWeight)
        {
            if (!(minimumLockout >= 0)) throw new ArgumentOutOfRangeException(nameof(minimumLockout));
            if (!(spoolMargin >= 0)) throw new ArgumentOutOfRangeException(nameof(spoolMargin));
            if (!(confirmWindow > 0)) throw new ArgumentOutOfRangeException(nameof(confirmWindow));
            if (!(firingPropellantFraction >= 0) || firingPropellantFraction >= 1) throw new ArgumentOutOfRangeException(nameof(firingPropellantFraction));
            if (!(releaseThrustToWeight > 0)) throw new ArgumentOutOfRangeException(nameof(releaseThrustToWeight));
            MinimumLockout = minimumLockout;
            SpoolMargin = spoolMargin;
            ConfirmWindow = confirmWindow;
            FiringPropellantFraction = firingPropellantFraction;
            ReleaseThrustToWeight = releaseThrustToWeight;
        }

        /// <summary>
        /// UX §3: lock-out max(1 s, spool + 0.5 s); a stage with more than 1 % of its propellant (firing or not, gate B1) drops on a second request within
        /// 2 s. Brief §A: a lift-off releases the stage below at thrust ≥ 1.2 × the departing stage's local weight (the pad's rule).
        /// </summary>
        public static StagingSettings Default => new StagingSettings(1.0, 0.5, 2.0, 0.01, 1.2);

        /// <summary>The shortest lock-out after an ignition or separation, s.</summary>
        public double MinimumLockout { get; }

        /// <summary>Added to the spool time of the engines just lit, s.</summary>
        public double SpoolMargin { get; }

        /// <summary>A second request within this of the first drops a stage with propellant, s.</summary>
        public double ConfirmWindow { get; }

        /// <summary>A stage holding more than this fraction of its propellant needs the second request to drop (0..1).</summary>
        public double FiringPropellantFraction { get; }

        /// <summary>A lift-off releases the stage below once the departing stage's thrust reaches this × its local weight.</summary>
        public double ReleaseThrustToWeight { get; }

        /// <summary>The lock-out after an activation that lights engines spooling in <paramref name="spoolTime"/> s (0 for none).</summary>
        public double LockoutFor(double spoolTime) => System.Math.Max(MinimumLockout, spoolTime > 0 ? spoolTime + SpoolMargin : 0.0);
    }
}
