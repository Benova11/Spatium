using Spatium.Core.Vehicles;

namespace Spatium.Core.Simulation
{
    /// <summary>A vehicle was destroyed (its situation is now <see cref="Situation.Destroyed"/>).</summary>
    public readonly struct VehicleDestroyed
    {
        public VehicleDestroyed(double time, VehicleId vehicle)
        {
            Time = time;
            Vehicle = vehicle;
        }

        public double Time { get; }
        public VehicleId Vehicle { get; }
    }
}
