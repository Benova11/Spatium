using Spatium.Core.Math;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// The shaped attitude command on one vehicle (<c>VehicleCommands.Slew</c>; saved): the direction the nose is commanded along
    /// at the step it was shaped at, the rate it turns at over the step from there, and the change of rate that step began with, all
    /// inertial. A command not
    /// continued from the step before (<see cref="IsContinuedAt"/>) starts afresh from the nose.
    /// </summary>
    public readonly struct SlewCommand
    {
        public SlewCommand(Vector3d direction, Vector3d rate, Vector3d acceleration, long stepIndex)
        {
            Direction = direction;
            Rate = rate;
            Acceleration = acceleration;
            NextStep = stepIndex + 1;
        }

        /// <summary>The commanded nose direction (unit, inertial); zero when never shaped.</summary>
        public Vector3d Direction { get; }

        /// <summary>Its angular velocity, rad/s (inertial; perpendicular to <see cref="Direction"/>).</summary>
        public Vector3d Rate { get; }

        /// <summary>Its angular acceleration over the last step, rad/s² (the controller's feed-forward).</summary>
        public Vector3d Acceleration { get; }

        /// <summary>The index of the step after the one it was shaped at; 0 when never shaped.</summary>
        public long NextStep { get; }

        /// <summary>True when this command was shaped at the step just before step <paramref name="stepIndex"/>.</summary>
        public bool IsContinuedAt(long stepIndex) => NextStep != 0 && NextStep == stepIndex;
    }
}
