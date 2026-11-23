using Spatium.Core.Power;
using Spatium.Core.Vehicles;
using Spatium.Core.VehicleSystems;

namespace Spatium.Core.Flight
{
    /// <summary>The reference <see cref="IThrusterSupply"/> (the rule is stated on the interface).</summary>
    public sealed class ThrusterSupply : IThrusterSupply
    {
        readonly IPartCatalog _parts;
        readonly IVehiclePower _power;
        readonly AttitudePropellantSettings _settings;

        public ThrusterSupply(IPartCatalog parts, IVehiclePower power, AttitudePropellantSettings settings)
        {
            _parts = parts;
            _power = power;
            _settings = settings;
        }

        public bool CanFire(VehicleState vehicle, int partIndex, IControlTorqueModule source)
        {
            if (!source.HasControlTorque || !_power.IsPowered(vehicle))
            {
                return false;
            }

            if (!(source is AttitudeThrusterModuleDefinition thrusters) || thrusters.Propulsion.IsFree)
            {
                return true;
            }

            if (Sealed(vehicle, thrusters.Propulsion))
            {
                return false;
            }

            int host = HostOf(vehicle, partIndex, thrusters.Propulsion);
            return host >= 0 && Available(vehicle, host, thrusters.Propulsion) > 0;
        }

        public int HostOf(VehicleState vehicle, int partIndex, RcsPropulsion propulsion)
        {
            if (propulsion.IsFree)
            {
                return -1;
            }

            if (HasTanks(vehicle.Parts[partIndex], propulsion))
            {
                return partIndex;
            }

            int parent = vehicle.IndexOfPart(vehicle.Parts[partIndex].ParentInstanceId);
            return parent >= 0 && HasTanks(vehicle.Parts[parent], propulsion) ? parent : -1;
        }

        public double Available(VehicleState vehicle, int host, RcsPropulsion propulsion)
        {
            if (host < 0)
            {
                return 0;
            }

            double deliverable = double.PositiveInfinity;
            for (int r = 0; r < propulsion.Ratios.Count; r++)
            {
                PropellantRatio ratio = propulsion.Ratios[r];
                if (ratio.MassFraction > 0)
                {
                    deliverable = System.Math.Min(deliverable, Amount(vehicle.Parts[host], ratio.Resource, false) / ratio.MassFraction);
                }
            }

            return double.IsPositiveInfinity(deliverable) ? 0 : deliverable;
        }

        public double Capacity(VehicleState vehicle, int host, RcsPropulsion propulsion)
        {
            if (host < 0)
            {
                return 0;
            }

            double total = 0;
            for (int r = 0; r < propulsion.Ratios.Count; r++)
            {
                total += Amount(vehicle.Parts[host], propulsion.Ratios[r].Resource, true);
            }

            return total;
        }

        public bool Sealed(VehicleState vehicle, RcsPropulsion propulsion)
        {
            if (propulsion.Order != SupplyOrder.Reserve)
            {
                return false;
            }

            for (int i = 0; i < vehicle.Parts.Count; i++)
            {
                var modules = _parts.Get(vehicle.Parts[i].DefinitionId).Modules;
                for (int m = 0; m < modules.Count; m++)
                {
                    if (modules[m] is AttitudeThrusterModuleDefinition other && !other.Propulsion.IsFree && other.Propulsion.Order == SupplyOrder.Primary)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        public void Draw(VehicleState vehicle, int host, RcsPropulsion propulsion, double mass, double time, ISystemEventLog log)
        {
            if (host < 0 || !(mass > 0))
            {
                return;
            }

            double capacity = Capacity(vehicle, host, propulsion);
            double before = Available(vehicle, host, propulsion);
            double burnt = System.Math.Min(before, mass);
            PartState part = vehicle.Parts[host];
            for (int r = 0; r < propulsion.Ratios.Count; r++)
            {
                Take(part, propulsion.Ratios[r].Resource, burnt * propulsion.Ratios[r].MassFraction);
            }

            vehicle.InvalidateMass();
            double after = before - burnt < 1e-9 ? 0 : before - burnt;
            if (capacity > 0)
            {
                Cross(vehicle, part, before / capacity, after / capacity, _settings.Caution, time, log);
                Cross(vehicle, part, before / capacity, after / capacity, _settings.Warning, time, log);
            }

            if (before > 0 && after <= 0)
            {
                log.Add(new VehicleSystemEvent(time, vehicle.Id, VehicleSystemEventKind.RcsEmpty, 0, 0, part.InstanceId));
            }
        }

        static void Cross(VehicleState vehicle, PartState host, double before, double after, double level, double time, ISystemEventLog log)
        {
            if (before > level && after <= level * (1 + 1e-12))
            {
                log.Add(new VehicleSystemEvent(time, vehicle.Id, VehicleSystemEventKind.RcsLow, level, 0, host.InstanceId));
            }
        }

        bool HasTanks(PartState part, RcsPropulsion propulsion)
        {
            var modules = _parts.Get(part.DefinitionId).Modules;
            for (int m = 0; m < modules.Count; m++)
            {
                if (modules[m] is TankModuleDefinition tank && propulsion.Ratios.Count > 0 && tank.Resource == propulsion.Ratios[0].Resource)
                {
                    return true;
                }
            }

            return false;
        }

        double Amount(PartState part, ResourceId resource, bool capacity)
        {
            double total = 0;
            var modules = _parts.Get(part.DefinitionId).Modules;
            for (int m = 0; m < modules.Count && m < part.Modules.Count; m++)
            {
                if (modules[m] is TankModuleDefinition tank && tank.Resource == resource && part.Modules[m] is TankModuleState state)
                {
                    total += capacity ? tank.Capacity : state.Amount;
                }
            }

            return total;
        }

        void Take(PartState part, ResourceId resource, double mass)
        {
            var modules = _parts.Get(part.DefinitionId).Modules;
            for (int m = 0; m < modules.Count && m < part.Modules.Count && mass > 0; m++)
            {
                if (modules[m] is TankModuleDefinition tank && tank.Resource == resource && part.Modules[m] is TankModuleState state)
                {
                    double taken = System.Math.Min(state.Amount, mass);
                    state.Amount = state.Amount - taken < 1e-9 ? 0 : state.Amount - taken;
                    mass -= taken;
                }
            }
        }
    }
}
