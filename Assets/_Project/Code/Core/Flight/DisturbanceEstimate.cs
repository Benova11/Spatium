using Spatium.Core.Math;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// The attitude loop's estimate of the torque acting on a vehicle besides its own control (<c>VehicleCommands.Disturbance</c>;
    /// saved): air, thrust off the centre of mass, what the actuators did not deliver. From one step to the next it is
    /// d = I·Δω/Δt + ω × Iω − τ_control, Δt the step the control was held for, low-pass filtered
    /// (<see cref="AttitudeControllerSettings.DisturbanceTimeConstant"/>). All vehicle frame. An estimate not continued from the step
    /// before — or formed over another step length, or before the part set changed (a staging, a part lost: the inertia jumps and the
    /// separation's impulse is no disturbance; S5 T9 review C5) — starts again from zero (<see cref="IsContinuedAt"/>).
    /// </summary>
    public readonly struct DisturbanceEstimate
    {
        public DisturbanceEstimate(Vector3d torque, Vector3d angularVelocity, Vector3d control, long stepIndex, double deltaTime, int partSet)
        {
            Torque = torque;
            AngularVelocity = angularVelocity;
            Control = control;
            NextStep = stepIndex + 1;
            DeltaTime = deltaTime;
            PartSet = partSet;
        }

        /// <summary>The filtered disturbance torque, N·m.</summary>
        public Vector3d Torque { get; }

        /// <summary>The angular velocity when it was formed, rad/s.</summary>
        public Vector3d AngularVelocity { get; }

        /// <summary>The control torque commanded then for the step from there, N·m.</summary>
        public Vector3d Control { get; }

        /// <summary>The index of the step after the one it was formed at; 0 with nothing recorded.</summary>
        public long NextStep { get; }

        /// <summary>The length of the step the control was held for, s.</summary>
        public double DeltaTime { get; }

        /// <summary>The vehicle's part-set revision when it was formed (<c>VehicleState.PartSetRevision</c>).</summary>
        public int PartSet { get; }

        /// <summary>
        /// True when the estimate was formed at the step just before step <paramref name="stepIndex"/>, over a step of
        /// <paramref name="deltaTime"/>, on part set <paramref name="partSet"/>.
        /// </summary>
        public bool IsContinuedAt(long stepIndex, double deltaTime, int partSet) =>
            NextStep != 0 && NextStep == stepIndex && DeltaTime.Equals(deltaTime) && PartSet == partSet;
    }
}
