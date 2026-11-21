using System;

namespace Spatium.Core.Contact
{
    /// <summary>
    /// The touchdown limits the report judges a landing against (brief §D, RM §4.3): outcomes of the model, shown as a gauge,
    /// never enforced. A leg's own rating (<c>LandingLegModuleDefinition.MaxLoad</c>) and stroke are leg data.
    /// </summary>
    public sealed class TouchdownLimits
    {
        public TouchdownLimits(double maxSinkRate, double maxSinkRateSloped, double slopedAbove, double maxHorizontalSpeed, double maxSlope,
            double firstPadsWindow)
        {
            if (!(firstPadsWindow >= 0)) throw new ArgumentOutOfRangeException(nameof(firstPadsWindow));
            FirstPadsWindow = firstPadsWindow;
            if (!(maxSinkRate > 0) || !(maxHorizontalSpeed > 0) || !(maxSlope > 0)) throw new ArgumentOutOfRangeException(nameof(maxSinkRate));
            if (!(maxSinkRateSloped > 0) || !(slopedAbove >= 0)) throw new ArgumentOutOfRangeException(nameof(maxSinkRateSloped));
            MaxSinkRateSloped = maxSinkRateSloped;
            SlopedAbove = slopedAbove;
            MaxSinkRate = maxSinkRate;
            MaxHorizontalSpeed = maxHorizontalSpeed;
            MaxSlope = maxSlope;
        }

        /// <summary>
        /// RM §4.3 and the astrodynamics review: v_z ≤ 3.0 m/s level, ≤ 2.5 m/s on a slope or when it lands "two legs first" (brief
        /// §D: two legs take the whole sink, 0.646 m stroke at 2.5 m/s); v_h ≤ 1.0 m/s, slope ≤ 12°. Producer defaults, (U): the
        /// slope past which the sloped limit applies, 5° (the review names none), and the two-legs-first window, 0.1 s — fewer than
        /// three pads loaded within 0.1 s of first contact (a 5° lean across the 4.9 m pad diagonal at 2.5 m/s brings the far pads
        /// down 0.17 s later).
        /// </summary>
        public static TouchdownLimits Default => new TouchdownLimits(3.0, 2.5, 5.0 * System.Math.PI / 180.0, 1.0, 12.0 * System.Math.PI / 180.0, 0.1);

        /// <summary>m/s, downward, on level ground.</summary>
        public double MaxSinkRate { get; }

        /// <summary>m/s, downward, on a slope past <see cref="SlopedAbove"/>.</summary>
        public double MaxSinkRateSloped { get; }

        /// <summary>The slope past which <see cref="MaxSinkRateSloped"/> applies, rad.</summary>
        public double SlopedAbove { get; }

        /// <summary>The sink-rate limit on ground of <paramref name="slope"/> (rad).</summary>
        public double SinkRateLimit(double slope) => slope > SlopedAbove ? MaxSinkRateSloped : MaxSinkRate;

        /// <summary>
        /// The sink-rate limit on ground of <paramref name="slope"/> (rad) when <paramref name="firstPads"/> pads were loaded within
        /// <see cref="FirstPadsWindow"/> of first contact: the sloped limit on a slope or when fewer than three took it ("two legs first").
        /// </summary>
        public double SinkRateLimit(double slope, int firstPads) => firstPads < 3 ? MaxSinkRateSloped : SinkRateLimit(slope);

        /// <summary>The window after first contact in which the pads that touch count as "first", s.</summary>
        public double FirstPadsWindow { get; }

        /// <summary>m/s.</summary>
        public double MaxHorizontalSpeed { get; }

        /// <summary>rad.</summary>
        public double MaxSlope { get; }
    }
}
