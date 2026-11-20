using Spatium.Core.Vehicles;

namespace Spatium.Core.Simulation
{
    /// <summary>A vehicle's situation changed (e.g. Prelaunch → Flying at clamp release).</summary>
    public readonly struct SituationChanged
    {
        public SituationChanged(double time, VehicleId vehicle, Situation from, Situation to)
        {
            Time = time;
            Vehicle = vehicle;
            From = from;
            To = to;
        }

        public double Time { get; }
        public VehicleId Vehicle { get; }
        public Situation From { get; }
        public Situation To { get; }
    }
}
