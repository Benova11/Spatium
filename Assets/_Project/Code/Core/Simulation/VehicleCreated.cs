using Spatium.Core.Vehicles;

namespace Spatium.Core.Simulation
{
    /// <summary>A vehicle came into being: spawned from a blueprint (<see cref="Origin"/> = None) or split off another.</summary>
    public readonly struct VehicleCreated
    {
        public VehicleCreated(double time, VehicleId vehicle, VehicleId origin)
        {
            Time = time;
            Vehicle = vehicle;
            Origin = origin;
        }

        public double Time { get; }
        public VehicleId Vehicle { get; }

        /// <summary>The vehicle it separated from; <see cref="VehicleId.None"/> when spawned.</summary>
        public VehicleId Origin { get; }
    }
}
