using Spatium.Core.Vehicles;

namespace Spatium.Core.Simulation
{
    /// <summary>A connection was separated: <see cref="Vehicle"/> kept its id, <see cref="Separated"/> is the new piece.</summary>
    public readonly struct StageSeparated
    {
        public StageSeparated(double time, VehicleId vehicle, VehicleId separated, int partInstanceId)
        {
            Time = time;
            Vehicle = vehicle;
            Separated = separated;
            PartInstanceId = partInstanceId;
        }

        public double Time { get; }

        /// <summary>The vehicle that kept the id (holds the highest-priority command module).</summary>
        public VehicleId Vehicle { get; }

        /// <summary>The newly created vehicle.</summary>
        public VehicleId Separated { get; }

        /// <summary>The part whose connection was cut (the decoupler, or the part on the child side of a break).</summary>
        public int PartInstanceId { get; }
    }
}
