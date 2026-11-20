using System;

namespace Spatium.Core.Contact
{
    /// <summary>
    /// When a vehicle on the ground counts as settled and is pinned (brief §D "Landed hold"): with ground contact, its speed
    /// relative to the surface below <see cref="Speed"/> and its rotation relative to the surface below <see cref="Rate"/>,
    /// without a break, for <see cref="Dwell"/>. A touchdown is abandoned once the vehicle has been off the ground for
    /// <see cref="BounceWindow"/> (a bounce shorter than that is part of the same touchdown). Hysteresis between held and free
    /// (S4 review finding 2): settling counts only while the net upward specific force without the ground (thrust, air, gravity,
    /// co-rotation) is at most −<see cref="LiftOffMargin"/>, and a held vehicle lifts off only once it is above +LiftOffMargin —
    /// so a lander hovering on its legs at T/W ≈ 1 stays in one state instead of cycling.
    /// </summary>
    public sealed class SettlingRule
    {
        public SettlingRule(double speed, double rate, double dwell, double bounceWindow, double liftOffMargin)
        {
            if (!(speed > 0) || !(rate > 0) || !(dwell >= 0) || !(bounceWindow > 0)) throw new ArgumentOutOfRangeException(nameof(speed));
            if (!(liftOffMargin >= 0)) throw new ArgumentOutOfRangeException(nameof(liftOffMargin));
            LiftOffMargin = liftOffMargin;
            Speed = speed;
            Rate = rate;
            Dwell = dwell;
            BounceWindow = bounceWindow;
        }

        /// <summary>The brief's values: 0.05 m/s, 0.005 rad/s, 1.0 s; bounces up to 2 s; the hold's hysteresis ±0.05 m/s² (3 % of lunar g).</summary>
        public static SettlingRule Default => new SettlingRule(0.05, 0.005, 1.0, 2.0, 0.05);

        /// <summary>m/s.</summary>
        public double Speed { get; }

        /// <summary>rad/s.</summary>
        public double Rate { get; }

        /// <summary>s.</summary>
        public double Dwell { get; }

        /// <summary>s.</summary>
        public double BounceWindow { get; }

        /// <summary>The hold's hysteresis on the net upward specific force without the ground, m/s².</summary>
        public double LiftOffMargin { get; }
    }
}
