using Spatium.Core.Math;

namespace Spatium.Core.Vehicles
{
    /// <summary>A command module: control authority, reaction wheels, crew seats.</summary>
    public sealed class CommandModuleDefinition : IPartModuleDefinition
    {
        public CommandModuleDefinition(Vector3d reactionTorque, int crewSeats, int controlPriority)
        {
            ReactionTorque = reactionTorque;
            CrewSeats = crewSeats;
            ControlPriority = controlPriority;
        }

        /// <summary>Largest reaction-wheel torque about the vehicle's X, Y, Z axes, N·m (each ≥ 0).</summary>
        public Vector3d ReactionTorque { get; }

        public int CrewSeats { get; }

        /// <summary>At a separation the half with the highest priority keeps the vehicle's id (crewed pods rank high).</summary>
        public int ControlPriority { get; }

        public IPartModuleState CreateState() => PassiveModuleState.Instance;
    }
}
