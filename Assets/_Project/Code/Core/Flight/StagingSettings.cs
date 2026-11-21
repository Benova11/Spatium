using System;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// The staging rules' tunables (UX return-and-entry §3, one home per number; the engine side maps them from
    /// <c>FlightControlSettings</c>; SI).
    /// </summary>
    public sealed class StagingSettings
    {
        public StagingSettings(double minimumLockout, double spoolMargin, double confirmWindow, double firingPropellantFraction)
        {
            if (!(minimumLockout >= 0)) throw new ArgumentOutOfRangeException(nameof(minimumLockout));
            if (!(spoolMargin >= 0)) throw new ArgumentOutOfRangeException(nameof(spoolMargin));
            if (!(confirmWindow > 0)) throw new ArgumentOutOfRangeException(nameof(confirmWindow));
            if (!(firingPropellantFraction >= 0) || firingPropellantFraction >= 1) throw new ArgumentOutOfRangeException(nameof(firingPropellantFraction));
            MinimumLockout = minimumLockout;
            SpoolMargin = spoolMargin;
            ConfirmWindow = confirmWindow;
            FiringPropellantFraction = firingPropellantFraction;
        }

        /// <summary>UX §3: lock-out max(1 s, spool + 0.5 s); a firing stage with more than 1 % of its propellant drops on a second request within 2 s.</summary>
        public static StagingSettings Default => new StagingSettings(1.0, 0.5, 2.0, 0.01);

        /// <summary>The shortest lock-out after an ignition or separation, s.</summary>
        public double MinimumLockout { get; }

        /// <summary>Added to the spool time of the engines just lit, s.</summary>
        public double SpoolMargin { get; }

        /// <summary>A second request within this of the first drops a firing stage, s.</summary>
        public double ConfirmWindow { get; }

        /// <summary>A firing stage holding more than this fraction of its propellant needs the second request (0..1).</summary>
        public double FiringPropellantFraction { get; }

        /// <summary>The lock-out after an activation that lights engines spooling in <paramref name="spoolTime"/> s (0 for none).</summary>
        public double LockoutFor(double spoolTime) => System.Math.Max(MinimumLockout, spoolTime > 0 ? spoolTime + SpoolMargin : 0.0);
    }
}
