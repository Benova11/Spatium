using Spatium.Core.Math;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// What an attitude mode asks of the controller (an immutable value): a target attitude (vehicle → inertial), held in full — or,
    /// for <see cref="AboutAxis"/>, only its rotation about one inertial axis (<see cref="Axis"/>, unit): the lifting-entry mode rolls the
    /// lift about the air-relative velocity and leaves pitch and yaw to the vehicle's own aerodynamic stability. For an axis-only
    /// command the controller tracks the error about that axis, damps the angular rate on every axis, and counters the estimated
    /// disturbance about that axis only — the air's trim moment, a real steady torque, is left to set the angle of attack.
    /// </summary>
    public readonly struct AttitudeCommand
    {
        AttitudeCommand(QuaternionD target, Vector3d axis)
        {
            Target = target;
            Axis = axis;
        }

        /// <summary>The attitude to hold, vehicle → inertial.</summary>
        public QuaternionD Target { get; }

        /// <summary>The one inertial axis whose rotation is held (unit); zero when the whole attitude is.</summary>
        public Vector3d Axis { get; }

        /// <summary>True when only the rotation about <see cref="Axis"/> is held.</summary>
        public bool IsAxisOnly => Axis.SqrMagnitude > 0;

        /// <summary>Hold the whole attitude <paramref name="target"/>.</summary>
        public static AttitudeCommand Hold(QuaternionD target) => new AttitudeCommand(target, Vector3d.Zero);

        /// <summary>Hold only the rotation about the unit <paramref name="axis"/> (inertial) that takes the vehicle to <paramref name="target"/>.</summary>
        public static AttitudeCommand AboutAxis(QuaternionD target, Vector3d axis) => new AttitudeCommand(target, axis.Normalized);
    }
}
