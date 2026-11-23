using Spatium.Core.Math;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// <see cref="AttitudeMode.EntrySpin"/> (S5 T9, astrodynamics review A2): a body-axis roll-rate command — the vehicle turned about its
    /// own +Z axis at <see cref="ControlInput.RollRate"/>, the rates about the other axes damped, the disturbance countered about the roll
    /// axis only (<see cref="AttitudeCommand.Spin"/>). A rate about the vehicle's axis, not a bank angle tracked about v_rel: tracking a
    /// bank slips as the flow turns, while a body rate is what the thrusters deliver directly, so the lift vector goes round at the
    /// commanded rate and averages out over the deceleration pulse. The air holds the angle of attack at trim, as in
    /// <see cref="AttitudeMode.Entry"/>. Allocation-free.
    /// </summary>
    public sealed class EntrySpinAttitude : IAttitudeTarget
    {
        public bool TryGetTarget(VehicleState vehicle, in ControlInput input, out AttitudeCommand command)
        {
            command = AttitudeCommand.Spin(vehicle.Attitude, vehicle.Attitude.Rotate(Vector3d.UnitZ), input.RollRate);
            return true;
        }
    }
}
