using Spatium.Core.Vehicles;
using Spatium.Core.VehicleSystems;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// Latches the pilot's attitude dead-band from the input onto the vehicle's commands (saved; S6 gate-4 N1) as a vehicle-system rule — in
    /// a fixed step and in a rails jump alike. It makes no stops (<see cref="ForecastsStops"/> false), so a forecast never runs it: the read
    /// paths (the hold's rates, the read-outs, the forecasts) read the dead-band through the input (<see cref="AttitudeHoldRule.DeadBand"/>)
    /// and write nothing.
    /// </summary>
    public sealed class DeadBandLatchRule : IVehicleSystemRule
    {
        readonly IControlInputBuffer _inputs;

        public DeadBandLatchRule(IControlInputBuffer inputs)
        {
            _inputs = inputs;
        }

        public bool ForecastsStops => false;

        public double NextBreak(in SystemSegment segment, double horizon) => double.PositiveInfinity;

        public void Advance(in SystemSegment segment, double dt, ISystemEventLog log)
        {
            if (_inputs.TryRead(segment.Vehicle.Id, out ControlInput input))
            {
                segment.Vehicle.Commands.DeadBand = input.DeadBand;
            }
        }
    }
}
