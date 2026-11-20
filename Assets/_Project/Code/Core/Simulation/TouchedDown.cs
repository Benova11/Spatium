using Spatium.Core.Vehicles;

namespace Spatium.Core.Simulation
{
    /// <summary>A vehicle touched the surface at <see cref="Speed"/> m/s (relative to the surface).</summary>
    public readonly struct TouchedDown
    {
        public TouchedDown(double time, VehicleId vehicle, double speed)
        {
            Time = time;
            Vehicle = vehicle;
            Speed = speed;
        }

        public double Time { get; }
        public VehicleId Vehicle { get; }
        public double Speed { get; }
    }
}
