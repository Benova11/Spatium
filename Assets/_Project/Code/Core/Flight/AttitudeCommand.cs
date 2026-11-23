using Spatium.Core.Math;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// What an attitude mode asks of the controller (an immutable value): a target attitude (vehicle → inertial), held in full — or,
    /// for <see cref="AboutAxis"/>, only its rotation about one inertial axis (<see cref="Axis"/>, unit): the lifting-entry mode rolls the
    /// lift about the air-relative velocity and leaves pitch and yaw to the vehicle's own aerodynamic stability. For an axis-only
    /// command the controller tracks the error about that axis, damps the angular rate on every axis, and counters the estimated
    /// disturbance about that axis only — the air's trim moment, a real steady torque, is left to set the angle of attack.
    /// <see cref="Spin"/> is the axis-only command that holds a <b>rate</b> about the axis instead of an angle (the entry SPIN mode's
    /// body-axis roll; S5 T9 review A2).
    /// </summary>
    public readonly struct AttitudeCommand
    {
        AttitudeCommand(QuaternionD target, Vector3d axis, double rate, bool holdsRate)
        {
            Target = target;
            Axis = axis;
            Rate = rate;
            HoldsRate = holdsRate;
        }

        /// <summary>The attitude to hold, vehicle → inertial.</summary>
        public QuaternionD Target { get; }

        /// <summary>The one inertial axis whose rotation is held (unit); zero when the whole attitude is.</summary>
        public Vector3d Axis { get; }

        /// <summary>The rate held about <see cref="Axis"/> (rad/s, right-handed), with <see cref="HoldsRate"/>.</summary>
        public double Rate { get; }

        /// <summary>True when a rate about <see cref="Axis"/> is held rather than an angle.</summary>
        public bool HoldsRate { get; }

        /// <summary>True when only the rotation about <see cref="Axis"/> is held.</summary>
        public bool IsAxisOnly => Axis.SqrMagnitude > 0;

        /// <summary>Hold the whole attitude <paramref name="target"/>.</summary>
        public static AttitudeCommand Hold(QuaternionD target) => new AttitudeCommand(target, Vector3d.Zero, 0, false);

        /// <summary>Hold only the rotation about the unit <paramref name="axis"/> (inertial) that takes the vehicle to <paramref name="target"/>.</summary>
        public static AttitudeCommand AboutAxis(QuaternionD target, Vector3d axis) => new AttitudeCommand(target, axis.Normalized, 0, false);

        /// <summary>Turn at <paramref name="rate"/> (rad/s) about <paramref name="axis"/> (inertial), the other axes' rates damped; <paramref name="attitude"/> the attitude now.</summary>
        public static AttitudeCommand Spin(QuaternionD attitude, Vector3d axis, double rate) => new AttitudeCommand(attitude, axis.Normalized, rate, true);
    }
}
