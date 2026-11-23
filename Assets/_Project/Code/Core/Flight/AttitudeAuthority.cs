using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// The reference <see cref="IAttitudeAuthority"/>: the actuators <see cref="TorqueActuators"/> uses — any control-torque module
    /// that can give torque now (<see cref="IControlTorqueModule"/>: wheels, attitude thrusters, fed per <see cref="IThrusterSupply"/>), or an engine with a gimbal range that
    /// has not flamed out (its authority comes with thrust, which the program commands). The orient time is the shaped command's
    /// slew (<see cref="SlewProfile.TimeFor"/>) on the authority available now: the loop follows the shaped command with its motion
    /// fed forward, so it reaches EXEC's ready gate with the command (LongRun <c>OrientTimeTests</c>: within 2 % for the mission's
    /// configurations).
    /// </summary>
    public sealed class AttitudeAuthority : IAttitudeAuthority
    {
        readonly UniverseState _universe;
        readonly IPartCatalog _parts;
        readonly IMassProperties _mass;
        readonly ITorqueActuators _actuators;
        readonly AttitudeControllerSettings _settings;
        readonly IThrusterSupply _supply;

        public AttitudeAuthority(UniverseState universe, IPartCatalog parts, IMassProperties mass, ITorqueActuators actuators, AttitudeControllerSettings settings,
            IThrusterSupply supply)
        {
            _supply = supply;
            _universe = universe;
            _parts = parts;
            _mass = mass;
            _actuators = actuators;
            _settings = settings;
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
                    if (definition.Modules[m] is IControlTorqueModule source && _supply.CanFire(vehicle, i, source))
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

        public double OrientTime(VehicleId id, double angle)
        {
            if (!_universe.TryGetVehicle(id, out VehicleState vehicle))
            {
                return double.PositiveInfinity;
            }

            MassProperties massProperties = _mass.Get(vehicle);
            SlewProfile profile = SlewProfile.For(_settings, _actuators.AvailableTorque(vehicle, in massProperties), massProperties.Inertia,
                vehicle.Program.AttitudeLimits);
            return profile.HasAuthority ? profile.TimeFor(angle) : double.PositiveInfinity;
        }
    }
}
