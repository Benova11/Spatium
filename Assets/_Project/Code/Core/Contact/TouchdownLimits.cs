using System;

namespace Spatium.Core.Contact
{
    /// <summary>
    /// The touchdown limits the report judges a landing against (brief §D, RM §4.3): outcomes of the model, shown as a gauge,
    /// never enforced. A leg's own rating (<c>LandingLegModuleDefinition.MaxLoad</c>) and stroke are leg data.
    /// </summary>
    public sealed class TouchdownLimits
    {
        public TouchdownLimits(double maxSinkRate, double maxHorizontalSpeed, double maxSlope)
        {
            if (!(maxSinkRate > 0) || !(maxHorizontalSpeed > 0) || !(maxSlope > 0)) throw new ArgumentOutOfRangeException(nameof(maxSinkRate));
            MaxSinkRate = maxSinkRate;
            MaxHorizontalSpeed = maxHorizontalSpeed;
            MaxSlope = maxSlope;
        }

        /// <summary>RM §4.3: v_z ≤ 3.0 m/s, v_h ≤ 1.0 m/s, slope ≤ 12°.</summary>
        public static TouchdownLimits Default => new TouchdownLimits(3.0, 1.0, 12.0 * System.Math.PI / 180.0);

        /// <summary>m/s, downward.</summary>
        public double MaxSinkRate { get; }

        /// <summary>m/s.</summary>
        public double MaxHorizontalSpeed { get; }

        /// <summary>rad.</summary>
        public double MaxSlope { get; }
    }
}
