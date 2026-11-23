using Spatium.Core.Flight;
using Spatium.Core.LifeSupport;
using Spatium.Core.Power;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;
using Spatium.Core.VehicleSystems;

namespace Spatium.Core.Mission
{
    /// <summary>
    /// Keeps the mission record's systems figures (<see cref="MissionSystemsRecord"/>; after the mission recorder in the step): for the recorded
    /// vehicle while the mission is not over, the lowest state of charge and the coverage from the vehicle's systems memory (counted by the rules,
    /// rails jumps included), the CO₂ peak, the pools and the RCS used; and the state of charge at the splashdown. A reading is taken on every
    /// step that crosses a multiple of <see cref="SampleInterval"/> of simulation time (a fixed step of any size, a rails jump), on the
    /// splashdown's step, and once on the step in which the mission ended (a crew lost inside a rails jump reads the state that jump left).
    /// Reads the models and the state directly (no read-outs: they allocate and forecast), allocation-free (S6 gate-4 S6).
    /// </summary>
    public sealed class MissionSystemsRecorderPhase : ISimulationPhase
    {
        /// <summary>How often the summary's figures are read, s of simulation time (a summary needs no finer).</summary>
        public const double SampleInterval = 1.0;

        readonly IPowerModel _power;
        readonly LifeSupportModel _life;
        readonly IThrusterSupply _supply;
        readonly IPartCatalog _parts;

        public MissionSystemsRecorderPhase(IPowerModel power, LifeSupportModel life, IThrusterSupply supply, IPartCatalog parts)
        {
            _power = power;
            _life = life;
            _supply = supply;
            _parts = parts;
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
            bool splashed = record.TryGetFirst(MissionEventKind.Splashdown, out _);
            bool endedThisStep = !double.IsNaN(record.EndTime) && record.EndTime >= context.Time;
            if (splashed && !double.IsNaN(systems.SplashStateOfCharge) || !double.IsNaN(record.EndTime) && !splashed && !endedThisStep)
            {
                return;
            }

            if (!splashed && !endedThisStep && !CrossesSample(in context))
            {
                return;
            }

            VehicleSystemsState memory = vehicle.Systems;
            systems.MinimumStateOfCharge = memory.MinimumStateOfCharge;
            systems.MinimumStateOfChargeAt = memory.MinimumStateOfChargeAt;
            systems.Coverage = memory.CountedTime > 0 ? memory.LinkedTime / memory.CountedTime : double.NaN;
            if (splashed)
            {
                // The state of charge needs no Sun: the bank's energy over its capacity.
                PowerBalance balance = _power.Balance(vehicle, universe.Time, default);
                if (balance.HasModel)
                {
                    systems.SplashStateOfCharge = balance.StateOfCharge;
                }
            }

            if (_life.TryGetCabin(vehicle, out Cabin cabin))
            {
                systems.PeakCarbonDioxide = cabin.State.PeakCarbonDioxidePressure;
                systems.Oxygen = _life.Total(vehicle, LifeSupportResources.Oxygen);
                systems.Water = _life.Total(vehicle, LifeSupportResources.Water);
                systems.Food = _life.Total(vehicle, LifeSupportResources.Food);
                systems.LithiumHydroxide = _life.Total(vehicle, LifeSupportResources.LithiumHydroxide);
            }

            RecordRcs(vehicle, systems);
        }

        /// <summary>True when the step's span [t, t + dt) reaches a multiple of the sample interval.</summary>
        static bool CrossesSample(in StepContext context) =>
            System.Math.Floor((context.Time + context.DeltaTime) / SampleInterval) > System.Math.Floor(context.Time / SampleInterval);

        /// <summary>Each RCS host the recorded vehicle's thrusters draw from: used = loaded − available (the supply's figures, one home).</summary>
        void RecordRcs(VehicleState vehicle, MissionSystemsRecord systems)
        {
            for (int i = 0; i < vehicle.Parts.Count; i++)
            {
                var modules = _parts.Get(vehicle.Parts[i].DefinitionId).Modules;
                for (int m = 0; m < modules.Count; m++)
                {
                    if (!(modules[m] is AttitudeThrusterModuleDefinition thrusters) || thrusters.Propulsion.IsFree)
                    {
                        continue;
                    }

                    int host = _supply.HostOf(vehicle, i, thrusters.Propulsion);
                    if (host < 0)
                    {
                        continue;
                    }

                    int id = vehicle.Parts[host].InstanceId;
                    double capacity = _supply.Capacity(vehicle, host, thrusters.Propulsion);
                    MissionRcsUse use = Find(systems, id);
                    if (use == null)
                    {
                        use = new MissionRcsUse { PartInstanceId = id, Loaded = capacity };
                        systems.Rcs.Add(use);
                    }

                    use.Used = capacity - _supply.Available(vehicle, host, thrusters.Propulsion);
                }
            }
        }

        static MissionRcsUse Find(MissionSystemsRecord systems, int partInstanceId)
        {
            for (int i = 0; i < systems.Rcs.Count; i++)
            {
                if (systems.Rcs[i].PartInstanceId == partInstanceId)
                {
                    return systems.Rcs[i];
                }
            }

            return null;
        }
    }
}
