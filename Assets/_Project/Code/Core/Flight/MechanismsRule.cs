using Spatium.Core.Vehicles;
using Spatium.Core.VehicleSystems;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// The wings and the antenna as a vehicle-system rule (M6): a deploy or stow commanded on the input acts at the start of the segment it is
    /// seen in — in a fixed step (where Control applies it too: idempotent) and in a rails jump, which runs no Control — and the motion is linear
    /// in time from there (<see cref="DeployableRule"/>; the power rule breaks where it ends). A pending command ends the segment at once (a
    /// sliver), so the rules after it see the appendage moving.
    /// </summary>
    public sealed class MechanismsRule : IVehicleSystemRule
    {
        readonly IControlInputBuffer _inputs;
        readonly IVehicleMechanisms _mechanisms;

        public MechanismsRule(IControlInputBuffer inputs, IVehicleMechanisms mechanisms)
        {
            _inputs = inputs;
            _mechanisms = mechanisms;
        }

        public bool ForecastsStops => false;

        public double NextBreak(in SystemSegment segment, double horizon) =>
            _inputs.TryRead(segment.Vehicle.Id, out ControlInput input) && _mechanisms.Pending(segment.Vehicle, in input, segment.Time) ? 0 : double.PositiveInfinity;

        public void Advance(in SystemSegment segment, double dt, ISystemEventLog log)
        {
            if (segment.Vehicle.Situation != Situation.Destroyed && _inputs.TryRead(segment.Vehicle.Id, out ControlInput input))
            {
                _mechanisms.ApplyAppendages(segment.Vehicle, in input, segment.Time);
            }
        }
    }
}
