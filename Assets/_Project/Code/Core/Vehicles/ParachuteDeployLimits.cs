using System;

namespace Spatium.Core.Vehicles
{
    /// <summary>
    /// A parachute set's deploy envelope (immutable data, M5 brief §F): the canopies tear above <see cref="MaxDynamicPressure"/> or
    /// <see cref="MaxMach"/>; <see cref="MinAltitude"/>…<see cref="MaxAltitude"/> (above the reference radius) is where the set is
    /// meant to be deployed — the automatic rule and the envelope's "ok" read it.
    /// </summary>
    public sealed class ParachuteDeployLimits
    {
        public ParachuteDeployLimits(double maxDynamicPressure, double maxMach, double minAltitude, double maxAltitude)
        {
            if (!(maxDynamicPressure > 0) || !(maxMach > 0) || !(maxAltitude > minAltitude))
            {
                throw new ArgumentOutOfRangeException(nameof(maxDynamicPressure), "Deploy limits need positive q and Mach and a non-empty altitude band.");
            }

            MaxDynamicPressure = maxDynamicPressure;
            MaxMach = maxMach;
            MinAltitude = minAltitude;
            MaxAltitude = maxAltitude;
        }

        /// <summary>Above this dynamic pressure, Pa, the canopies tear.</summary>
        public double MaxDynamicPressure { get; }

        /// <summary>Above this Mach number the canopies tear.</summary>
        public double MaxMach { get; }

        /// <summary>Lowest deploy altitude, m.</summary>
        public double MinAltitude { get; }

        /// <summary>Highest deploy altitude, m (+∞ for none).</summary>
        public double MaxAltitude { get; }
    }
}
