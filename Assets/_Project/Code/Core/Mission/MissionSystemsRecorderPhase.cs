using Spatium.Core.Flight;
using Spatium.Core.LifeSupport;
using Spatium.Core.Power;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Mission
{
    /// <summary>
    /// Keeps the mission record's systems figures (<see cref="MissionSystemsRecord"/>; after the mission recorder in the step): for the recorded
    /// vehicle while the mission is not over, the lowest state of charge and the coverage from the vehicle's systems memory (counted by the rules,
    /// rails jumps included), the CO₂ peak, the pools and the RCS used; and the state of charge at the splashdown.
    /// </summary>
    public sealed class MissionSystemsRecorderPhase : ISimulationPhase
    {
        readonly IPowerReadouts _power;
        readonly ILifeSupportReadouts _life;
        readonly IAttitudePropellantReadouts _rcs;

        public MissionSystemsRecorderPhase(IPowerReadouts power, ILifeSupportReadouts life, IAttitudePropellantReadouts rcs)
        {
            _power = power;
            _life = life;
            _rcs = rcs;
        }

        public double MaxStep => double.PositiveInfinity;

        public void Step(UniverseState universe, in StepContext context)
        {
            MissionRecord record = universe.Mission;
            if (record.Vehicle == VehicleId.None || !universe.TryGetVehicle(record.Vehicle, out VehicleState vehicle) || vehicle.Situation == Situation.Destroyed)
            {
                return;
            }

            MissionSystemsRecord systems = record.Systems;
            // Once a second of fixed steps is enough for a summary (the read-outs allocate); the splashdown is caught on its step.
            bool splashed = record.TryGetFirst(MissionEventKind.Splashdown, out _);
            if (splashed && !double.IsNaN(systems.SplashStateOfCharge) || !double.IsNaN(record.EndTime) && !splashed)
            {
                return;
            }

            if (!splashed && context.StepIndex % 50 != 0)
            {
                return;
            }

            VehicleSystemsState memory = vehicle.Systems;
            systems.MinimumStateOfCharge = memory.MinimumStateOfCharge;
            systems.MinimumStateOfChargeAt = memory.MinimumStateOfChargeAt;
            systems.Coverage = memory.CountedTime > 0 ? memory.LinkedTime / memory.CountedTime : double.NaN;
            if (splashed && _power.TryGet(vehicle.Id, out PowerReadout power))
            {
                systems.SplashStateOfCharge = power.StateOfCharge;
            }

            if (_life.TryGet(vehicle.Id, out LifeSupportReadout life))
            {
                systems.PeakCarbonDioxide = life.PeakCarbonDioxide;
                for (int i = 0; i < life.Pools.Count; i++)
                {
                    PoolReadout pool = life.Pools[i];
                    if (pool.Resource == LifeSupportResources.Oxygen) systems.Oxygen = pool.Total;
                    else if (pool.Resource == LifeSupportResources.Water) systems.Water = pool.Total;
                    else if (pool.Resource == LifeSupportResources.Food) systems.Food = pool.Total;
                    else if (pool.Resource == LifeSupportResources.LithiumHydroxide) systems.LithiumHydroxide = pool.Total;
                }
            }

            if (_rcs.TryGet(vehicle.Id, out AttitudePropellantReadout rcs))
            {
                for (int i = 0; i < rcs.Hosts.Count; i++)
                {
                    RcsHostReadout host = rcs.Hosts[i];
                    MissionRcsUse use = systems.Rcs.Find(u => u.PartInstanceId == host.PartInstanceId);
                    if (use == null)
                    {
                        use = new MissionRcsUse { PartInstanceId = host.PartInstanceId, Loaded = host.Capacity };
                        systems.Rcs.Add(use);
                    }

                    use.Used = host.Capacity - host.Amount;
                }
            }
        }
    }
}
