namespace Spatium.Core.Flight
{
    /// <summary>How long a vehicle takes to turn its nose onto a direction and settle there (<see cref="IAttitudeAuthority.Turn"/>), SI.</summary>
    public readonly struct TurnEstimate
    {
        public TurnEstimate(double angle, double time, double peakRate)
        {
            Angle = angle;
            Time = time;
            PeakRate = peakRate;
        }

        /// <summary>No turn possible (no authority, unknown vehicle): infinite time.</summary>
        public static TurnEstimate Impossible(double angle) => new TurnEstimate(angle, double.PositiveInfinity, 0.0);

        /// <summary>The angle between the nose and the direction now, rad.</summary>
        public double Angle { get; }

        /// <summary>Time to turn and settle inside the ready gate (EXEC's ORIENT), s; +∞ when the vehicle cannot turn.</summary>
        public double Time { get; }

        /// <summary>The fastest rate reached on the way, rad/s (the node panel's "at 0.17 deg/s").</summary>
        public double PeakRate { get; }

        /// <summary>True when the vehicle can make the turn.</summary>
        public bool Possible => !double.IsInfinity(Time);
    }
}
