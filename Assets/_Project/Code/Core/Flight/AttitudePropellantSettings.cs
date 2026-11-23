using System;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// The attitude-propellant tunables (M6 brief §5; one home, mapped from the simulation settings asset): the AUTO dead-bands — coasting,
    /// and pointing while a flight program is engaged (ORIENT, EXEC) — the nozzles fired per limit-cycle pulse, and the host warning
    /// fractions (25 %, 10 %).
    /// </summary>
    public sealed class AttitudePropellantSettings
    {
        public AttitudePropellantSettings(double coastingDeadBand, double pointingDeadBand, int pulseNozzles, double caution, double warning)
        {
            if (!(coastingDeadBand > 0) || !(pointingDeadBand > 0)) throw new ArgumentOutOfRangeException(nameof(coastingDeadBand));
            if (pulseNozzles < 1) throw new ArgumentOutOfRangeException(nameof(pulseNozzles));
            CoastingDeadBand = coastingDeadBand;
            PointingDeadBand = pointingDeadBand;
            PulseNozzles = pulseNozzles;
            Caution = caution;
            Warning = warning;
        }

        public static AttitudePropellantSettings Default { get; } =
            new AttitudePropellantSettings(2.0 * Math.MathD.DegreesToRadians, 0.5 * Math.MathD.DegreesToRadians, 2, 0.25, 0.10);

        /// <summary>AUTO dead-band while coasting, rad.</summary>
        public double CoastingDeadBand { get; }

        /// <summary>AUTO dead-band while a flight program is engaged, rad.</summary>
        public double PointingDeadBand { get; }

        /// <summary>Nozzles fired together in one minimum-impulse pulse (n).</summary>
        public int PulseNozzles { get; }

        /// <summary>Host fraction left that cautions (0.25).</summary>
        public double Caution { get; }

        /// <summary>Host fraction left that warns (0.10).</summary>
        public double Warning { get; }
    }
}
