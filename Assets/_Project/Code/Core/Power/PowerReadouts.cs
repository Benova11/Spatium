using System.Collections.Generic;
using Spatium.Core.Math;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;
using Spatium.Core.VehicleSystems;

namespace Spatium.Core.Power
{
    /// <summary>The power read-outs the HUD, the map and the cockpit show (UX living-vehicle §15 <c>power.*</c>, <c>capsule_alone.*</c>).</summary>
    public interface IPowerReadouts
    {
        bool TryGet(VehicleId vehicle, out PowerReadout readout);

        /// <summary>
        /// The capsule's power if the parts carrying <paramref name="partInstanceIds"/> flew alone from <paramref name="separation"/> (UX §6.2, the
        /// jettison confirm): its endurance on its own battery at its flight load (s), whether the bus dies before <paramref name="interfaceTime"/>,
        /// and its state of charge at <paramref name="splashTime"/> and after <paramref name="recoveryWait"/> s more on its recovery load.
        /// </summary>
        CapsuleAlonePower CapsuleAlone(VehicleId vehicle, IReadOnlyList<int> partInstanceIds, double separation, double interfaceTime, double splashTime, double recoveryWait);
    }

    /// <summary>The capsule-alone forecast (UX §15 <c>capsule_alone.*</c>).</summary>
    public readonly struct CapsuleAlonePower
    {
        public CapsuleAlonePower(double endurance, bool busDeadBeforeInterface, double splashStateOfCharge, double recoveryStateOfCharge)
        {
            Endurance = endurance;
            BusDeadBeforeInterface = busDeadBeforeInterface;
            SplashStateOfCharge = splashStateOfCharge;
            RecoveryStateOfCharge = recoveryStateOfCharge;
        }

        public double Endurance { get; }
        public bool BusDeadBeforeInterface { get; }
        public double SplashStateOfCharge { get; }
        public double RecoveryStateOfCharge { get; }
    }

    /// <summary>
    /// The reference <see cref="IPowerReadouts"/>. "Empty in" is the vehicle systems' own walk (<see cref="IVehicleSystems.NextEvent"/>: the bus's
    /// death through every shadow ahead, UX §17.2), never the current rate; sunlight changes by the shadow search over one revolution.
    /// </summary>
    public sealed class PowerReadouts : IPowerReadouts
    {
        readonly UniverseState _universe;
        readonly IPowerModel _model;
        readonly ISunlight _sunlight;
        readonly IVehicleSystems _systems;
        readonly IVehiclePaths _paths;
        readonly PowerSettings _settings;
        readonly SystemsForecastSettings _search;

        public PowerReadouts(UniverseState universe, IPowerModel model, ISunlight sunlight, IVehicleSystems systems, IVehiclePaths paths, PowerSettings settings,
            SystemsForecastSettings search)
        {
            _universe = universe;
            _model = model;
            _sunlight = sunlight;
            _systems = systems;
            _paths = paths;
            _settings = settings;
            _search = search;
        }

        public bool TryGet(VehicleId id, out PowerReadout readout)
        {
            readout = default;
            if (!_universe.TryGetVehicle(id, out VehicleState vehicle) || vehicle.Situation == Situation.Destroyed)
            {
                return false;
            }

            double now = _universe.Time;
            IVehiclePath path = _paths.For(vehicle, now);
            SunState sun = _sunlight.At(path.Body, path.PositionAt(now), now);
            PowerBalance balance = _model.Balance(vehicle, now, in sun);
            if (!balance.HasModel)
            {
                return false;
            }

            double period = path.SampleStep(1);
            double horizon = double.IsInfinity(period) ? _search.ReadoutHorizon : System.Math.Min(period, _search.ReadoutHorizon);
            Next(path, sun.Sunlit, now, horizon, out double change);
            double emptyIn = _systems.NextEvent(vehicle, now, _search.ReadoutHorizon, VehicleSystemEventKind.BusDead, out double dead) ? dead - now : double.NaN;
            double rate = _model.EnergyRate(in balance);
            double fullIn = rate > 0 && balance.Energy < balance.Capacity && (balance.Capacity - balance.Energy) / rate < change - now
                ? (balance.Capacity - balance.Energy) / rate
                : double.NaN;
            readout = new PowerReadout(balance.StateOfCharge, balance.Energy, balance.Capacity, vehicle.Systems.BusUp, vehicle.Situation == Situation.Prelaunch,
                balance.Generation, balance.Load, emptyIn, fullIn, Minimum(vehicle, path, in balance, sun.Sunlit, now, change, period), !sun.Sunlit, sun.ShadowBody,
                sun.Sunlit ? change - now : double.NaN, sun.Sunlit ? double.NaN : change - now, Wings(vehicle, now, in sun), vehicle.Systems.BusDeadCause,
                _settings.Floor, _settings.Restart);
            return true;
        }

        public CapsuleAlonePower CapsuleAlone(VehicleId id, IReadOnlyList<int> partInstanceIds, double separation, double interfaceTime, double splashTime, double recoveryWait)
        {
            if (!_universe.TryGetVehicle(id, out VehicleState vehicle))
            {
                return default;
            }

            // The capsule's own bank (at the vehicle's common state of charge) and its loads in flight and recovered, as its load table gives them.
            double soc = 0, capacity = 0;
            var probe = new SunState(false, Bodies.BodyId.None, Vector3d.UnitX, 0);
            PowerBalance whole = _model.Balance(vehicle, _universe.Time, in probe);
            soc = whole.StateOfCharge;
            capacity = CapsuleCapacity(vehicle, partInstanceIds);
            double flight = CapsuleLoad(vehicle, partInstanceIds, LoadPhase.Flight), recovered = CapsuleLoad(vehicle, partInstanceIds, LoadPhase.Recovered);
            if (!(capacity > 0) || !(flight > 0))
            {
                return new CapsuleAlonePower(double.PositiveInfinity, false, soc, soc);
            }

            double usable = (soc - _settings.Floor) * capacity * _settings.DischargeEfficiency;
            double endurance = usable / flight;
            double atSplash = soc - flight * (splashTime - separation) / _settings.DischargeEfficiency / capacity;
            double afterRecovery = atSplash - recovered * recoveryWait / _settings.DischargeEfficiency / capacity;
            return new CapsuleAlonePower(endurance, separation + endurance < interfaceTime, atSplash, afterRecovery);
        }

        double CapsuleCapacity(VehicleState vehicle, IReadOnlyList<int> parts)
        {
            double capacity = 0;
            for (int k = 0; k < parts.Count; k++)
            {
                int index = vehicle.IndexOfPart(parts[k]);
                if (index >= 0 && vehicle.Parts[index].Modules != null)
                {
                    for (int m = 0; m < vehicle.Parts[index].Modules.Count; m++)
                    {
                        if (vehicle.Parts[index].Modules[m] is BatteryModuleState battery)
                        {
                            capacity += battery.Energy > 0 ? battery.Energy / System.Math.Max(1e-12, StateOf(vehicle)) : 0;
                        }
                    }
                }
            }

            return capacity;
        }

        double StateOf(VehicleState vehicle)
        {
            var probe = new SunState(false, Bodies.BodyId.None, Vector3d.UnitX, 0);
            return _model.Balance(vehicle, _universe.Time, in probe).StateOfCharge;
        }

        /// <summary>The flight (or recovered) load the parts' tables give with a living crew (entry's extra excluded), W.</summary>
        double CapsuleLoad(VehicleState vehicle, IReadOnlyList<int> parts, LoadPhase phase)
        {
            double load = 0;
            for (int k = 0; k < parts.Count; k++)
            {
                int index = vehicle.IndexOfPart(parts[k]);
                if (index < 0)
                {
                    continue;
                }

                foreach (LoadEntry entry in Entries(vehicle, index))
                {
                    bool counts = (entry.Phase == LoadPhase.Any || entry.Phase == phase) && (entry.Condition == LoadCondition.Always || entry.Condition == LoadCondition.Crewed);
                    load += counts ? entry.Watts : 0;
                }
            }

            return load;
        }

        IEnumerable<LoadEntry> Entries(VehicleState vehicle, int index)
        {
            PartState part = vehicle.Parts[index];
            foreach (IPartModuleState state in part.Modules)
            {
                _ = state;
            }

            return LoadTable(part);
        }

        IReadOnlyList<LoadEntry> LoadTable(PartState part) => _loadTables.TryGetValue(part.DefinitionId, out IReadOnlyList<LoadEntry> table) ? table : Empty;

        static readonly LoadEntry[] Empty = new LoadEntry[0];
        readonly Dictionary<string, IReadOnlyList<LoadEntry>> _loadTables = new Dictionary<string, IReadOnlyList<LoadEntry>>();

        /// <summary>The bank's lowest point over the coming revolution: the end of the next shadow (or of this one), at the rates of light and shadow now.</summary>
        double Minimum(VehicleState vehicle, IVehiclePath path, in PowerBalance balance, bool sunlit, double now, double change, double period)
        {
            double soc = balance.StateOfCharge;
            if (double.IsInfinity(period) || double.IsInfinity(change) || !(balance.Capacity > 0))
            {
                return soc;
            }

            var dark = new PowerBalance(balance.Energy, balance.Capacity, balance.MaxCharge, 0, balance.Load, balance.Wings, balance.WingsDeployed, 0, balance.BestSine,
                balance.WingsRated);
            double shadowRate = _model.EnergyRate(in dark) / balance.Capacity, lightRate = _model.EnergyRate(in balance) / balance.Capacity;
            if (!sunlit)
            {
                return System.Math.Max(0, soc + shadowRate * (change - now));
            }

            Next(path, false, change, change + period, out double exit);
            double atEntry = System.Math.Min(1, soc + lightRate * (change - now));
            return System.Math.Max(0, System.Math.Min(soc, atEntry + shadowRate * (exit - change)));
        }

        void Next(IVehiclePath path, bool sunlit, double from, double horizon, out double at)
        {
            var signal = new Lit(_sunlight, path);
            double step = System.Math.Min(path.SampleStep(_search.SamplesPerRevolution), _search.MaxSampleStep);
            if (!TransitionSearch.First(ref signal, sunlit ? 1 : 0, from, from + horizon, step, _search.Tolerance, out at))
            {
                at = double.PositiveInfinity;
            }
        }

        WingReadout[] Wings(VehicleState vehicle, double now, in SunState sun)
        {
            var wings = new List<WingReadout>();
            for (int i = 0; i < vehicle.Parts.Count; i++)
            {
                PartState part = vehicle.Parts[i];
                for (int m = 0; m < part.Modules.Count; m++)
                {
                    if (part.Modules[m] is DeployableModuleState state && _wingOf(part, m) is SolarPanelModuleDefinition wing)
                    {
                        Vector3d boom = vehicle.Attitude.Rotate(part.Rotation.Rotate(wing.TrackingAxis));
                        double sine = Vector3d.Cross(boom, sun.Direction).Magnitude;
                        bool deployed = DeployableRule.IsDeployed(wing, state, now);
                        wings.Add(new WingReadout(part.InstanceId, state.Target, DeployableRule.Extension(wing, state, now), DeployableRule.TimeToRest(wing, state, now), sine,
                            deployed && sun.Sunlit ? wing.Output(sun.Flux, sine) : 0));
                    }
                }
            }

            return wings.ToArray();
        }

        System.Func<PartState, int, IPartModuleDefinition> _wingOf = (part, m) => null;

        struct Lit : ITimeSignal
        {
            readonly ISunlight _sunlight;
            readonly IVehiclePath _path;

            public Lit(ISunlight sunlight, IVehiclePath path)
            {
                _sunlight = sunlight;
                _path = path;
            }

            public int StateAt(double time) => _sunlight.At(_path.Body, _path.PositionAt(time), time).Sunlit ? 1 : 0;
        }
    }
}
