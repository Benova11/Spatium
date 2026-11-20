using System;

namespace Spatium.Core.Contact
{
    /// <summary>
    /// When a vehicle on the ground counts as settled and is pinned (brief §D "Landed hold"): with ground contact, its speed
    /// relative to the surface below <see cref="Speed"/> and its rotation relative to the surface below <see cref="Rate"/>,
    /// without a break, for <see cref="Dwell"/>. A touchdown is abandoned once the vehicle has been off the ground for
    /// <see cref="BounceWindow"/> (a bounce shorter than that is part of the same touchdown).
    /// </summary>
    public sealed class SettlingRule
    {
        public SettlingRule(double speed, double rate, double dwell, double bounceWindow)
        {
            if (!(speed > 0) || !(rate > 0) || !(dwell >= 0) || !(bounceWindow > 0)) throw new ArgumentOutOfRangeException(nameof(speed));
            Speed = speed;
            Rate = rate;
            Dwell = dwell;
            BounceWindow = bounceWindow;
        }

        /// <summary>The brief's values: 0.05 m/s, 0.005 rad/s, 1.0 s; bounces up to 2 s.</summary>
        public static SettlingRule Default => new SettlingRule(0.05, 0.005, 1.0, 2.0);

        /// <summary>m/s.</summary>
        public double Speed { get; }

        /// <summary>rad/s.</summary>
        public double Rate { get; }

        /// <summary>s.</summary>
        public double Dwell { get; }

        /// <summary>s.</summary>
        public double BounceWindow { get; }
    }
}
