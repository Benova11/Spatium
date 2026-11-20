using System;

namespace Spatium.Core.Contact
{
    /// <summary>
    /// The touchdown limits the report judges a landing against (brief §D, RM §4.3): outcomes of the model, shown as a gauge,
    /// never enforced. A leg's own rating (<c>LandingLegModuleDefinition.MaxLoad</c>) and stroke are leg data.
    /// </summary>
    public sealed class TouchdownLimits
    {
        public TouchdownLimits(double maxSinkRate, double maxSinkRateSloped, double slopedAbove, double maxHorizontalSpeed, double maxSlope)
        {
            if (!(maxSinkRate > 0) || !(maxHorizontalSpeed > 0) || !(maxSlope > 0)) throw new ArgumentOutOfRangeException(nameof(maxSinkRate));
            if (!(maxSinkRateSloped > 0) || !(slopedAbove >= 0)) throw new ArgumentOutOfRangeException(nameof(maxSinkRateSloped));
            MaxSinkRateSloped = maxSinkRateSloped;
            SlopedAbove = slopedAbove;
            MaxSinkRate = maxSinkRate;
            MaxHorizontalSpeed = maxHorizontalSpeed;
            MaxSlope = maxSlope;
        }

        /// <summary>
        /// RM §4.3 and the astrodynamics review: v_z ≤ 3.0 m/s level, ≤ 2.5 m/s on a slope (taken as one past 5° (U): the review
        /// names no threshold), v_h ≤ 1.0 m/s, slope ≤ 12°. (The review's "two legs first" case is not detected yet.)
        /// </summary>
        public static TouchdownLimits Default => new TouchdownLimits(3.0, 2.5, 5.0 * System.Math.PI / 180.0, 1.0, 12.0 * System.Math.PI / 180.0);

        /// <summary>m/s, downward, on level ground.</summary>
        public double MaxSinkRate { get; }

        /// <summary>m/s, downward, on a slope past <see cref="SlopedAbove"/>.</summary>
        public double MaxSinkRateSloped { get; }

        /// <summary>The slope past which <see cref="MaxSinkRateSloped"/> applies, rad.</summary>
        public double SlopedAbove { get; }

        /// <summary>The sink-rate limit on ground of <paramref name="slope"/> (rad).</summary>
        public double SinkRateLimit(double slope) => slope > SlopedAbove ? MaxSinkRateSloped : MaxSinkRate;

        /// <summary>m/s.</summary>
        public double MaxHorizontalSpeed { get; }

        /// <summary>rad.</summary>
        public double MaxSlope { get; }
    }
}
