using Spatium.Core.Math;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// The shaped attitude command on one vehicle (<c>VehicleCommands.Slew</c>; saved): the direction the nose is commanded along
    /// at the step it was shaped at, the target it closes on, and the closing motion — its rate over the step from there and the
    /// change of rate that step began with — all inertial (<see cref="AttitudeSlewLimiter"/>). A command not continued from the
    /// step before (<see cref="IsContinuedAt"/>) starts afresh from the nose.
    /// </summary>
    public readonly struct SlewCommand
    {
        public SlewCommand(Vector3d direction, Vector3d rate, Vector3d acceleration, Vector3d target, long stepIndex)
        {
            Direction = direction;
            Rate = rate;
            Acceleration = acceleration;
            Target = target;
            NextStep = stepIndex + 1;
        }

        /// <summary>The commanded nose direction (unit, inertial); zero when never shaped.</summary>
        public Vector3d Direction { get; }

        /// <summary>Its closing angular velocity toward the target, rad/s (inertial; perpendicular to <see cref="Direction"/>).</summary>
        public Vector3d Rate { get; }

        /// <summary>The closing motion's angular acceleration over the step, rad/s² (the controller's feed-forward).</summary>
        public Vector3d Acceleration { get; }

        /// <summary>The target direction it was shaped toward (unit, inertial).</summary>
        public Vector3d Target { get; }

        /// <summary>The index of the step after the one it was shaped at; 0 when never shaped.</summary>
        public long NextStep { get; }

        /// <summary>True when this command was shaped at the step just before step <paramref name="stepIndex"/>.</summary>
        public bool IsContinuedAt(long stepIndex) => NextStep != 0 && NextStep == stepIndex;
    }
}
