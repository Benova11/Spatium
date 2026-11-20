using Spatium.Core.Vehicles;

namespace Spatium.Core.Simulation
{
    /// <summary>A part's connection failed (structure, heat, impact).</summary>
    public readonly struct PartBroken
    {
        public PartBroken(double time, VehicleId vehicle, int partInstanceId)
        {
            Time = time;
            Vehicle = vehicle;
            PartInstanceId = partInstanceId;
        }

        public double Time { get; }
        public VehicleId Vehicle { get; }
        public int PartInstanceId { get; }
    }
}
