using Spatium.Core.Aerodynamics;
using Spatium.Core.Power;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// The reference <see cref="IVehicleMechanisms"/>. "Enclosed" is the appendage's host (its parent part) with no side exposed to the air
    /// (<see cref="IStackShadowing"/>: inside a shroud) — the stowed-appendage rule.
    /// </summary>
    public sealed class VehicleMechanisms : IVehicleMechanisms
    {
        readonly ILandingGearCommands _gear;
        readonly IPartCatalog _parts;
        readonly IVehiclePower _power;
        readonly IStackShadowing _shadowing;

        public VehicleMechanisms(ILandingGearCommands gear, IPartCatalog parts, IVehiclePower power, IStackShadowing shadowing)
        {
            _gear = gear;
            _parts = parts;
            _power = power;
            _shadowing = shadowing;
        }

        public void Apply(VehicleState vehicle, in ControlInput input, double time)
        {
            if (input.Gear == GearCommand.Deploy)
            {
                _gear.Deploy(vehicle, time);
            }
            else if (input.Gear == GearCommand.Stow)
            {
                _gear.Stow(vehicle, time);
            }

            ApplyAppendages(vehicle, in input, time);
        }

        public bool ApplyAppendages(VehicleState vehicle, in ControlInput input, double time) => Walk(vehicle, in input, time, true);

        public bool Pending(VehicleState vehicle, in ControlInput input, double time) => Walk(vehicle, in input, time, false);

        /// <summary>Each wing and antenna the input asks to move: moved when <paramref name="act"/> (refusals respected); true if any would or did move.</summary>
        bool Walk(VehicleState vehicle, in ControlInput input, double time, bool act)
        {
            if (input.Wings == DeployCommand.None && input.Antenna == DeployCommand.None)
            {
                return false;
            }

            bool any = false;
            for (int i = 0; i < vehicle.Parts.Count; i++)
            {
                PartState part = vehicle.Parts[i];
                var modules = _parts.Get(part.DefinitionId).Modules;
                for (int m = 0; m < modules.Count && m < part.Modules.Count; m++)
                {
                    if (!(modules[m] is IDeployableModule deployable) || !(deployable.DeployTime > 0) || !(part.Modules[m] is DeployableModuleState state))
                    {
                        continue;
                    }

                    DeployCommand command = deployable is SolarPanelModuleDefinition ? input.Wings : deployable is AntennaModuleDefinition ? input.Antenna : DeployCommand.None;
                    DeployTarget target = command == DeployCommand.Deploy ? DeployTarget.Deployed : DeployTarget.Stowed;
                    if (command == DeployCommand.None || state.Target == target)
                    {
                        continue;
                    }

                    bool refused = target == DeployTarget.Deployed ? RefusalFor(vehicle, i, time) != Flight.DeployRefusal.None : !_power.IsPowered(vehicle);
                    if (!refused)
                    {
                        any = true;
                        if (act)
                        {
                            DeployableRule.Command(deployable, state, target, time);
                        }
                    }
                }
            }

            return any;
        }

        public DeployRefusal RefusalFor(VehicleState vehicle, int partIndex, double time)
        {
            if (!_power.IsPowered(vehicle))
            {
                return Flight.DeployRefusal.NoPower;
            }

            PartState part = vehicle.Parts[partIndex];
            int host = vehicle.IndexOfPart(part.ParentInstanceId);
            if (host >= 0 && !(_shadowing.Exposure(vehicle)[host].SideLength > 1e-6))
            {
                return Flight.DeployRefusal.Enclosed;
            }

            var modules = _parts.Get(part.DefinitionId).Modules;
            for (int m = 0; m < modules.Count; m++)
            {
                if (modules[m] is IDeployableModule deployable && vehicle.ProperAcceleration.Magnitude > deployable.LoadLimit)
                {
                    return Flight.DeployRefusal.OverLoadLimit;
                }
            }

            return Flight.DeployRefusal.None;
        }
    }
}
