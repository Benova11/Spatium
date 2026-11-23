using Spatium.Core.Math;

namespace Spatium.Core.Vehicles
{
    /// <summary>
    /// A command module: control authority, crew seats, and its own control torque (reaction wheels, or the stand-in for a
    /// capsule's thrusters) as a fixed limit per vehicle axis. Like stage thrusters (<see cref="AttitudeThrusterModuleDefinition"/>)
    /// the torque costs no propellant yet. A crewed module carries its crew's acceleration limit (<see cref="CrewLoadRule"/>).
    /// </summary>
    public sealed class CommandModuleDefinition : IControlTorqueModule
    {
        /// <param name="crewAccelerationLimit">The crew's sustained acceleration limit, m/s² (UX return-and-entry §20.1: 12 g); +∞ none.</param>
        /// <param name="crewLimitTolerance">How long it may be exceeded before it counts, s.</param>
        public CommandModuleDefinition(Vector3d reactionTorque, int crewSeats, int controlPriority, double crewAccelerationLimit = double.PositiveInfinity,
            double crewLimitTolerance = 0)
        {
            ReactionTorque = reactionTorque;
            CrewSeats = crewSeats;
            ControlPriority = controlPriority;
            CrewAccelerationLimit = crewAccelerationLimit > 0 ? crewAccelerationLimit : double.PositiveInfinity;
            CrewLimitTolerance = System.Math.Max(0, crewLimitTolerance);
        }

        /// <summary>Largest control torque about the vehicle's X, Y, Z axes, N·m (each ≥ 0).</summary>
        public Vector3d ReactionTorque { get; }

        public int CrewSeats { get; }

        /// <summary>At a separation the half with the highest priority keeps the vehicle's id (crewed pods rank high).</summary>
        public int ControlPriority { get; }

        /// <summary>The crew's sustained acceleration limit, m/s² (+∞: none).</summary>
        public double CrewAccelerationLimit { get; }

        /// <summary>How long the sensed acceleration may stay above <see cref="CrewAccelerationLimit"/> before it counts, s.</summary>
        public double CrewLimitTolerance { get; }

        public bool HasControlTorque => ReactionTorque.SqrMagnitude > 0;

        /// <summary>The same limits wherever the module sits (wheels give a pure torque).</summary>
        public Vector3d TorqueAbout(Vector3d partPosition, QuaternionD partRotation, Vector3d centreOfMass) => ReactionTorque;

        public IPartModuleState CreateState() => PassiveModuleState.Instance;
    }
}
