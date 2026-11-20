using Spatium.Core.Vehicles;

namespace Spatium.Core.Simulation
{
    /// <summary>A touchdown finished — the vehicle settled (landed, hard, tipped) or was destroyed — with its report.</summary>
    public readonly struct TouchdownAssessed
    {
        public TouchdownAssessed(double time, VehicleId vehicle, TouchdownReport report)
        {
            Time = time;
            Vehicle = vehicle;
            Report = report;
        }

        public double Time { get; }
        public VehicleId Vehicle { get; }
        public TouchdownReport Report { get; }
    }
}
