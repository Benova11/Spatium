using Spatium.Core.Vehicles;

namespace Spatium.Core.Simulation
{
    /// <summary>An engine ignited, shut down or flamed out.</summary>
    public readonly struct EngineStateChanged
    {
        public EngineStateChanged(double time, VehicleId vehicle, int partInstanceId, EngineEvent change)
        {
            Time = time;
            Vehicle = vehicle;
            PartInstanceId = partInstanceId;
            Change = change;
        }

        public double Time { get; }
        public VehicleId Vehicle { get; }
        public int PartInstanceId { get; }
        public EngineEvent Change { get; }
    }
}
