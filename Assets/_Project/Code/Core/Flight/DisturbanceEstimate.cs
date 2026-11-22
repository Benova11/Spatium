using Spatium.Core.Math;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// The attitude loop's estimate of the torque acting on a vehicle besides its own control (<c>VehicleCommands.Disturbance</c>;
    /// saved): air, thrust off the centre of mass, what the actuators did not deliver. From one step to the next it is
    /// d = I·Δω/dt + ω × Iω − τ_control, low-pass filtered (<see cref="AttitudeControllerSettings.DisturbanceTimeConstant"/>).
    /// All vehicle frame. An estimate not continued from the step before (<see cref="IsContinuedAt"/>) starts again from zero.
    /// </summary>
    public readonly struct DisturbanceEstimate
    {
        public DisturbanceEstimate(Vector3d torque, Vector3d angularVelocity, Vector3d control, long stepIndex)
        {
            Torque = torque;
            AngularVelocity = angularVelocity;
            Control = control;
            NextStep = stepIndex + 1;
        }

        /// <summary>The filtered disturbance torque, N·m.</summary>
        public Vector3d Torque { get; }

        /// <summary>The angular velocity when it was formed, rad/s.</summary>
        public Vector3d AngularVelocity { get; }

        /// <summary>The control torque commanded then for the step from there, N·m.</summary>
        public Vector3d Control { get; }

        /// <summary>The index of the step after the one it was formed at; 0 with nothing recorded.</summary>
        public long NextStep { get; }

        /// <summary>True when the estimate was formed at the step just before step <paramref name="stepIndex"/>.</summary>
        public bool IsContinuedAt(long stepIndex) => NextStep != 0 && NextStep == stepIndex;
    }
}
