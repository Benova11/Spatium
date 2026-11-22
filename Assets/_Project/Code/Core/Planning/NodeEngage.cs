namespace Spatium.Core.Planning
{
    /// <summary>
    /// When EXEC must be engaged for a node (UX return-and-entry §4, §17 <c>burn.orient_time_s</c>, <c>burn.engage_by_s</c>,
    /// <c>burn.max_turn_rate_rad_s</c> (as the mean rate)): the turn to the node's burn vector from the attitude now, and engage-by = ignition − turn −
    /// margin. Simulation times, s; angles rad. <see cref="Known"/> false when the node cannot be anchored or the vehicle cannot turn.
    /// </summary>
    public readonly struct NodeEngage
    {
        public NodeEngage(double angle, double orientTime, double peakRate, double ignition, double engageBy)
        {
            Angle = angle;
            OrientTime = orientTime;
            PeakRate = peakRate;
            Ignition = ignition;
            EngageBy = engageBy;
        }

        /// <summary>Nothing known.</summary>
        public static NodeEngage Unknown => new NodeEngage(double.NaN, double.NaN, double.NaN, double.NaN, double.NaN);

        /// <summary>The turn from the nose now to the burn vector, rad.</summary>
        public double Angle { get; }

        /// <summary>The turn and settle time (ORIENT), s.</summary>
        public double OrientTime { get; }

        /// <summary>The turn's mean rate (angle over orient time), rad/s.</summary>
        public double PeakRate { get; }

        /// <summary>The ignition, t_n − t½.</summary>
        public double Ignition { get; }

        /// <summary>The last time EXEC can be engaged and still turn in time.</summary>
        public double EngageBy { get; }

        public bool Known => !double.IsNaN(EngageBy) && !double.IsInfinity(EngageBy);
    }
}
