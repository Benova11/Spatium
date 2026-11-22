using Spatium.Core.Math;

namespace Spatium.Core.Vehicles
{
    /// <summary>
    /// A command module: control authority, crew seats, and its own control torque (reaction wheels, or the stand-in for a
    /// capsule's thrusters) as a fixed limit per vehicle axis. Like stage thrusters (<see cref="AttitudeThrusterModuleDefinition"/>)
    /// the torque costs no propellant yet.
    /// </summary>
    public sealed class CommandModuleDefinition : IControlTorqueModule
    {
        public CommandModuleDefinition(Vector3d reactionTorque, int crewSeats, int controlPriority)
        {
            ReactionTorque = reactionTorque;
            CrewSeats = crewSeats;
            ControlPriority = controlPriority;
        }

        /// <summary>Largest control torque about the vehicle's X, Y, Z axes, N·m (each ≥ 0).</summary>
        public Vector3d ReactionTorque { get; }

        public int CrewSeats { get; }

        /// <summary>At a separation the half with the highest priority keeps the vehicle's id (crewed pods rank high).</summary>
        public int ControlPriority { get; }

        public bool HasControlTorque => ReactionTorque.SqrMagnitude > 0;

        /// <summary>The same limits wherever the module sits (wheels give a pure torque).</summary>
        public Vector3d TorqueAbout(Vector3d partPosition, QuaternionD partRotation, Vector3d centreOfMass) => ReactionTorque;

        public IPartModuleState CreateState() => PassiveModuleState.Instance;
    }
}
