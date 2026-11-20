using Spatium.Core.Bodies;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Simulation
{
    /// <summary>A vehicle's reference body changed (sphere-of-influence crossing).</summary>
    public readonly struct ReferenceBodyChanged
    {
        public ReferenceBodyChanged(double time, VehicleId vehicle, BodyId from, BodyId to)
        {
            Time = time;
            Vehicle = vehicle;
            From = from;
            To = to;
        }

        public double Time { get; }
        public VehicleId Vehicle { get; }
        public BodyId From { get; }
        public BodyId To { get; }
    }
}
