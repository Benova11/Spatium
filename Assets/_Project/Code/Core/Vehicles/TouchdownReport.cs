using System.Collections.Generic;

namespace Spatium.Core.Vehicles
{
    /// <summary>
    /// What happened in one touchdown, from first contact to the vehicle settling (or being destroyed): the contact state, the
    /// peaks, the static tip check and the outcome against the touchdown limits (brief §D; UX §7.6 and §12 "touchdown").
    /// Immutable; one is made per touchdown.
    /// </summary>
    public sealed class TouchdownReport
    {
        public TouchdownReport(
            double time,
            double sinkRate,
            double horizontalSpeed,
            double tilt,
            double slope,
            IReadOnlyList<LegTouchdown> legs,
            double peakLoad,
            double settledTilt,
            double tipLimit,
            TouchdownLimit exceeded,
            TouchdownOutcome outcome)
        {
            Time = time;
            SinkRate = sinkRate;
            HorizontalSpeed = horizontalSpeed;
            Tilt = tilt;
            Slope = slope;
            Legs = legs;
            PeakLoad = peakLoad;
            SettledTilt = settledTilt;
            TipLimit = tipLimit;
            Exceeded = exceeded;
            Outcome = outcome;
        }

        /// <summary>First contact, simulation time, s.</summary>
        public double Time { get; }

        /// <summary>Descent speed relative to the surface at first contact (positive downward), m/s.</summary>
        public double SinkRate { get; }

        /// <summary>Horizontal speed relative to the surface at first contact, m/s.</summary>
        public double HorizontalSpeed { get; }

        /// <summary>Angle between the vehicle's +Z (thrust/up axis) and the local vertical at first contact, rad.</summary>
        public double Tilt { get; }

        /// <summary>The ground's slope under the vehicle at first contact, rad.</summary>
        public double Slope { get; }

        /// <summary>Per landing leg (in part order), its peaks.</summary>
        public IReadOnlyList<LegTouchdown> Legs { get; }

        /// <summary>The largest normal load on any contact point, N.</summary>
        public double PeakLoad { get; }

        /// <summary>The vehicle's tilt from the local vertical once settled (or when destroyed), rad.</summary>
        public double SettledTilt { get; }

        /// <summary>
        /// Its static tip angle on level ground, atan(margin/h): the CoM's distance from the deployed feet's support polygon edge
        /// over its height above them (rad; +∞ for a vehicle without legs, judged by its outcome alone).
        /// </summary>
        public double TipLimit { get; }

        public TouchdownLimit Exceeded { get; }

        public TouchdownOutcome Outcome { get; }

        public bool WithinLimits => Exceeded == TouchdownLimit.None;
    }
}
