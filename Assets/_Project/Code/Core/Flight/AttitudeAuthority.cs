using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// The reference <see cref="IAttitudeAuthority"/>: the actuators <see cref="TorqueActuators"/> uses — a command module's
    /// reaction wheels (any non-zero <see cref="CommandModuleDefinition.ReactionTorque"/>), or an engine with a gimbal range that
    /// has not flamed out (its authority comes with thrust, which the program commands).
    /// </summary>
    public sealed class AttitudeAuthority : IAttitudeAuthority
    {
        readonly UniverseState _universe;
        readonly IPartCatalog _parts;

        public AttitudeAuthority(UniverseState universe, IPartCatalog parts)
        {
            _universe = universe;
            _parts = parts;
        }

        public bool HasAuthority(VehicleId id)
        {
            if (!_universe.TryGetVehicle(id, out VehicleState vehicle))
            {
                return false;
            }

            for (int i = 0; i < vehicle.Parts.Count; i++)
            {
                PartState part = vehicle.Parts[i];
                PartDefinition definition = _parts.Get(part.DefinitionId);
                for (int m = 0; m < definition.Modules.Count; m++)
                {
                    if (definition.Modules[m] is CommandModuleDefinition command && command.ReactionTorque.SqrMagnitude > 0)
                    {
                        return true;
                    }

                    if (definition.Modules[m] is EngineModuleDefinition engine && engine.GimbalRange > 0
                        && part.Modules[m] is EngineModuleState state && !state.FlamedOut)
                    {
                        return true;
                    }
                }
            }

            return false;
        }
    }
}
