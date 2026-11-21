using System;
using Spatium.Core.Math;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// TERMINAL's law (brief §D 3): descend at <see cref="UpperRate"/> above <see cref="RateSwitchAltitude"/> radar altitude and
    /// <see cref="LowerRate"/> below it (plus the pilot's trim, <see cref="TrimStep"/> a click); vertical a_z = (v_ref − v_z)/τ_v,
    /// horizontal a_h = −v_h/τ_h; tilt under <see cref="MaxTilt"/>; engine cut at the first pad stroke past
    /// <see cref="ContactStroke"/>. Immutable, SI.
    /// </summary>
    public sealed class DescentTerminal
    {
        public DescentTerminal(double upperRate, double lowerRate, double rateSwitchAltitude, double verticalTimeConstant, double horizontalTimeConstant,
            double maxTilt, double trimStep, double contactStroke, double minimumDescentRate)
        {
            if (!(upperRate > 0) || !(lowerRate > 0)) throw new ArgumentOutOfRangeException(nameof(upperRate));
            if (!(rateSwitchAltitude >= 0)) throw new ArgumentOutOfRangeException(nameof(rateSwitchAltitude));
            if (!(verticalTimeConstant > 0) || !(horizontalTimeConstant > 0)) throw new ArgumentOutOfRangeException(nameof(verticalTimeConstant));
            if (!(maxTilt > 0)) throw new ArgumentOutOfRangeException(nameof(maxTilt));
            if (!(trimStep > 0)) throw new ArgumentOutOfRangeException(nameof(trimStep));
            if (!(contactStroke > 0)) throw new ArgumentOutOfRangeException(nameof(contactStroke));
            if (!(minimumDescentRate > 0)) throw new ArgumentOutOfRangeException(nameof(minimumDescentRate));
            UpperRate = upperRate;
            LowerRate = lowerRate;
            RateSwitchAltitude = rateSwitchAltitude;
            VerticalTimeConstant = verticalTimeConstant;
            HorizontalTimeConstant = horizontalTimeConstant;
            MaxTilt = maxTilt;
            TrimStep = trimStep;
            ContactStroke = contactStroke;
            MinimumDescentRate = minimumDescentRate;
        }

        /// <summary>
        /// Brief §D: 1.5 m/s above 15 m, 1.0 m/s below; τ_v 1 s, τ_h 3 s; tilt ≤ 15°; the trim ±0.5 m/s a click (UX §7.5; the brief
        /// says 0.3 — the UX's player-facing value is kept), never trimmed slower than 0.1 m/s down (TERMINAL does not climb); engine cut at
        /// 0.02 m of stroke.
        /// </summary>
        public static DescentTerminal Default => new DescentTerminal(1.5, 1.0, 15.0, 1.0, 3.0, 15.0 * MathD.DegreesToRadians, 0.5, 0.02, 0.1);

        /// <summary>Descent rate above <see cref="RateSwitchAltitude"/>, m/s (positive down).</summary>
        public double UpperRate { get; }

        /// <summary>Descent rate below it, m/s.</summary>
        public double LowerRate { get; }

        /// <summary>m radar altitude.</summary>
        public double RateSwitchAltitude { get; }

        /// <summary>τ_v, s.</summary>
        public double VerticalTimeConstant { get; }

        /// <summary>τ_h, s.</summary>
        public double HorizontalTimeConstant { get; }

        /// <summary>rad.</summary>
        public double MaxTilt { get; }

        /// <summary>The descent-rate trim per throttle-key click, m/s.</summary>
        public double TrimStep { get; }

        /// <summary>A pad stroke past this is contact: the engine is cut, m.</summary>
        public double ContactStroke { get; }

        /// <summary>The trimmed descent rate never goes under this, m/s (positive down): the trim slows the descent, never reverses it.</summary>
        public double MinimumDescentRate { get; }
    }
}
