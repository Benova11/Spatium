namespace Spatium.Core.Vehicles
{
    /// <summary>The highest dynamic pressure a vehicle has flown through (max-Q) and where (saved with the vehicle; default = none yet).</summary>
    public readonly struct DynamicPressurePeak
    {
        public DynamicPressurePeak(double dynamicPressure, double time, double altitude)
        {
            DynamicPressure = dynamicPressure;
            Time = time;
            Altitude = altitude;
        }

        /// <summary>The peak q, Pa (0 before the vehicle has moved through air).</summary>
        public double DynamicPressure { get; }

        /// <summary>Simulation time of the peak, s since J2000.</summary>
        public double Time { get; }

        /// <summary>Altitude of the peak above the reference radius, m.</summary>
        public double Altitude { get; }
    }
}
