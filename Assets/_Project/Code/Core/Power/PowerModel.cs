using Spatium.Core.Math;
using Spatium.Core.Vehicles;
using Spatium.Core.VehicleSystems;

namespace Spatium.Core.Power
{
    /// <summary>The reference <see cref="IPowerModel"/> (the rule is stated on the interface).</summary>
    public sealed class PowerModel : IPowerModel
    {
        readonly IPartCatalog _parts;
        readonly LoadConditions _conditions;
        readonly PowerSettings _settings;

        public PowerModel(IPartCatalog parts, LoadConditions conditions, PowerSettings settings)
        {
            _parts = parts;
            _conditions = conditions;
            _settings = settings;
        }

        public PowerBalance Balance(VehicleState vehicle, double time, in SunState sun)
        {
            double energy = 0, capacity = 0, maxCharge = 0, generation = 0, load = 0, rest = 0, best = 0, rated = 0;
            int wings = 0, deployed = 0;
            bool busUp = vehicle.Systems.BusUp;
            bool recovered = _conditions.Recovered(vehicle);
            for (int i = 0; i < vehicle.Parts.Count; i++)
            {
                PartState part = vehicle.Parts[i];
                var modules = _parts.Get(part.DefinitionId).Modules;
                for (int m = 0; m < modules.Count && m < part.Modules.Count; m++)
                {
                    switch (modules[m])
                    {
                        case BatteryModuleDefinition battery when part.Modules[m] is BatteryModuleState stored:
                            energy += stored.Energy;
                            capacity += battery.Capacity;
                            maxCharge += battery.MaxPower;
                            break;
                        case SolarPanelModuleDefinition wing when part.Modules[m] is DeployableModuleState state:
                            wings++;
                            rated += wing.Output(sun.Flux, 1);
                            rest = System.Math.Max(rest, DeployableRule.TimeToRest(wing, state, time));
                            if (DeployableRule.IsDeployed(wing, state, time))
                            {
                                deployed++;
                                Vector3d boom = vehicle.Attitude.Rotate(part.Rotation.Rotate(wing.TrackingAxis));
                                double sine = Vector3d.Cross(boom, sun.Direction).Magnitude;
                                best = System.Math.Max(best, sine);
                                generation += sun.Sunlit ? wing.Output(sun.Flux, sine) : 0;
                            }

                            break;
                        case ElectricalLoadModuleDefinition loads when busUp:
                            for (int e = 0; e < loads.Entries.Count; e++)
                            {
                                LoadEntry entry = loads.Entries[e];
                                if (_conditions.Draws(in entry, vehicle, i, time, recovered))
                                {
                                    load += entry.Watts;
                                }
                            }

                            break;
                    }
                }
            }

            return new PowerBalance(energy, capacity, maxCharge, generation, load, wings, deployed, rest, best, rated);
        }

        public double EnergyRate(in PowerBalance balance)
        {
            double net = balance.Net;
            if (net > 0)
            {
                return balance.Energy >= balance.Capacity ? 0 : _settings.ChargeEfficiency * System.Math.Min(net, balance.MaxCharge);
            }

            return net / _settings.DischargeEfficiency;
        }

        public void Wings(VehicleState vehicle, double time, in SunState sun, System.Collections.Generic.List<WingReadout> into)
        {
            into.Clear();
            for (int i = 0; i < vehicle.Parts.Count; i++)
            {
                PartState part = vehicle.Parts[i];
                var modules = _parts.Get(part.DefinitionId).Modules;
                for (int m = 0; m < modules.Count && m < part.Modules.Count; m++)
                {
                    if (modules[m] is SolarPanelModuleDefinition wing && part.Modules[m] is DeployableModuleState state)
                    {
                        Vector3d boom = vehicle.Attitude.Rotate(part.Rotation.Rotate(wing.TrackingAxis));
                        double sine = Vector3d.Cross(boom, sun.Direction).Magnitude;
                        bool working = DeployableRule.IsDeployed(wing, state, time) && sun.Sunlit;
                        into.Add(new WingReadout(part.InstanceId, state.Target, DeployableRule.Extension(wing, state, time), DeployableRule.TimeToRest(wing, state, time),
                            sine, working ? wing.Output(sun.Flux, sine) : 0));
                    }
                }
            }
        }

        public void PartsAlone(VehicleState vehicle, System.Collections.Generic.IReadOnlyList<int> parts, out double capacity, out double flightLoad, out double recoveredLoad)
        {
            capacity = 0;
            flightLoad = 0;
            recoveredLoad = 0;
            for (int k = 0; k < parts.Count; k++)
            {
                int index = vehicle.IndexOfPart(parts[k]);
                if (index < 0)
                {
                    continue;
                }

                var modules = _parts.Get(vehicle.Parts[index].DefinitionId).Modules;
                for (int m = 0; m < modules.Count; m++)
                {
                    if (modules[m] is BatteryModuleDefinition battery)
                    {
                        capacity += battery.Capacity;
                    }
                    else if (modules[m] is ElectricalLoadModuleDefinition loads)
                    {
                        for (int e = 0; e < loads.Entries.Count; e++)
                        {
                            LoadEntry entry = loads.Entries[e];
                            if (entry.Condition != LoadCondition.Always && entry.Condition != LoadCondition.Crewed)
                            {
                                continue;
                            }

                            flightLoad += entry.Phase != LoadPhase.Recovered ? entry.Watts : 0;
                            recoveredLoad += entry.Phase != LoadPhase.Flight ? entry.Watts : 0;
                        }
                    }
                }
            }
        }

        public void Store(VehicleState vehicle, double energy)
        {
            double capacity = 0;
            for (int i = 0; i < vehicle.Parts.Count; i++)
            {
                PartState part = vehicle.Parts[i];
                var modules = _parts.Get(part.DefinitionId).Modules;
                for (int m = 0; m < modules.Count && m < part.Modules.Count; m++)
                {
                    if (modules[m] is BatteryModuleDefinition battery)
                    {
                        capacity += battery.Capacity;
                    }
                }
            }

            double soc = capacity > 0 ? MathD.Clamp01(energy / capacity) : 0;
            for (int i = 0; i < vehicle.Parts.Count; i++)
            {
                PartState part = vehicle.Parts[i];
                var modules = _parts.Get(part.DefinitionId).Modules;
                for (int m = 0; m < modules.Count && m < part.Modules.Count; m++)
                {
                    if (modules[m] is BatteryModuleDefinition battery && part.Modules[m] is BatteryModuleState stored)
                    {
                        stored.Energy = soc * battery.Capacity;
                    }
                }
            }
        }
    }
}
