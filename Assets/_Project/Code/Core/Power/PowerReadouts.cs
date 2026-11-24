using System.Collections.Generic;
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
        /// The capsule's power if the parts <paramref name="partInstanceIds"/> flew alone from <paramref name="separation"/> (UX §6.2, the jettison
        /// confirm): its endurance on its own battery at its flight load (s), whether the bus dies before <paramref name="interfaceTime"/>, and its
        /// state of charge at <paramref name="splashTime"/> and after <paramref name="recoveryWait"/> s more on its recovery load
        /// (<see cref="CapsuleAloneForecast"/>, the one estimator). With every part kept, the flight load is what the vehicle draws now (its
        /// entry loads included), not the parts' standing list.
        /// </summary>
        CapsuleAlonePower CapsuleAlone(VehicleId vehicle, IReadOnlyList<int> partInstanceIds, double separation, double interfaceTime, double splashTime, double recoveryWait);
    }

    /// <summary>The capsule-alone forecast (UX §15 <c>capsule_alone.*</c>).</summary>
    public readonly struct CapsuleAlonePower
    {
        public CapsuleAlonePower(double endurance, bool busDeadBeforeInterface, double splashStateOfCharge, double recoveryStateOfCharge,
            double emptyAt = double.PositiveInfinity)
        {
            EmptyAt = emptyAt;
            Endurance = endurance;
            BusDeadBeforeInterface = busDeadBeforeInterface;
            SplashStateOfCharge = splashStateOfCharge;
            RecoveryStateOfCharge = recoveryStateOfCharge;
        }

        /// <summary>Seconds on its own battery from the separation to the floor.</summary>
        public double Endurance { get; }

        public bool BusDeadBeforeInterface { get; }
        public double SplashStateOfCharge { get; }
        public double RecoveryStateOfCharge { get; }

        /// <summary>When the bus drops on the flight load to splashdown and the recovered load after it, s (simulation time; +∞: never).</summary>
        public double EmptyAt { get; }
    }

    /// <summary>
    /// The reference <see cref="IPowerReadouts"/>. "Empty in" is the vehicle systems' own walk (<see cref="IVehicleSystems.NextEvent"/>: the bus's
    /// death through every shadow ahead, UX §17.2), never the current rate; sunlight changes by the shadow search; the revolution's minimum from the
    /// rates of light and shadow now. Not for every frame at high warp: the walk looks up to the read-out horizon ahead (cache per frame in the UI).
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
            double change = Next(path, sun.Sunlit, now, double.IsInfinity(period) ? _search.ReadoutHorizon : System.Math.Min(period, _search.ReadoutHorizon));
            double emptyIn = _systems.NextEvent(vehicle, now, _search.ReadoutHorizon, VehicleSystemEventKind.BusDead, out double dead) ? dead - now : double.NaN;
            double rate = _model.EnergyRate(in balance);
            double toFull = rate > 0 ? (balance.Capacity - balance.Energy) / rate : double.NaN;
            double fullIn = toFull > 0 && toFull < change - now ? toFull : double.NaN;
            var wings = new List<WingReadout>();
            _model.Wings(vehicle, now, in sun, wings);
            readout = new PowerReadout(balance.StateOfCharge, balance.Energy, balance.Capacity, vehicle.Systems.BusUp, vehicle.Situation == Situation.Prelaunch,
                balance.Generation, balance.Load, emptyIn, fullIn, Minimum(path, in balance, sun.Sunlit, now, change, period), !sun.Sunlit, sun.ShadowBody,
                sun.Sunlit ? change - now : double.NaN, sun.Sunlit ? double.NaN : change - now, wings, vehicle.Systems.BusDeadCause, _settings.Floor, _settings.Restart,
                balance.EdgeOn(sun.Sunlit, _settings.EdgeOnSine), balance.Shortfall(_settings.EdgeOnSine));
            return true;
        }

        public CapsuleAlonePower CapsuleAlone(VehicleId id, IReadOnlyList<int> partInstanceIds, double separation, double interfaceTime, double splashTime,
            double recoveryWait)
        {
            if (!_universe.TryGetVehicle(id, out VehicleState vehicle))
            {
                return default;
            }

            var dark = new SunState(false, Bodies.BodyId.None, Math.Vector3d.UnitX, 0);
            PowerBalance balance = _model.Balance(vehicle, _universe.Time, in dark);
            double soc = balance.StateOfCharge;
            _model.PartsAlone(vehicle, partInstanceIds, out double capacity, out double flight, out double recovered);
            if (partInstanceIds.Count >= vehicle.Parts.Count && balance.Load > 0)
            {
                flight = balance.Load;
            }

            if (!(capacity > 0) || !(flight > 0))
            {
                return new CapsuleAlonePower(double.PositiveInfinity, false, soc, soc);
            }

            double eta = _settings.DischargeEfficiency;
            double endurance = CapsuleAloneForecast.Endurance(soc, _settings.Floor, capacity, eta, flight);
            double atSplash = CapsuleAloneForecast.StateOfChargeAfter(soc, flight, splashTime - separation, capacity, eta);
            double afterRecovery = CapsuleAloneForecast.StateOfChargeAfter(atSplash, recovered, recoveryWait, capacity, eta);
            double emptyAt = CapsuleAloneForecast.EmptyAt(soc, _settings.Floor, capacity, eta, separation, splashTime, flight, recovered);
            return new CapsuleAlonePower(endurance, separation + endurance < interfaceTime, atSplash, afterRecovery, emptyAt);
        }

        /// <summary>The bank's lowest point over the coming revolution: the end of the next shadow (or of this one), at the rates of light and shadow now.</summary>
        double Minimum(IVehiclePath path, in PowerBalance balance, bool sunlit, double now, double change, double period)
        {
            double soc = balance.StateOfCharge;
            if (double.IsInfinity(period) || double.IsInfinity(change))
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

            double exit = Next(path, false, change, period);
            double atEntry = System.Math.Min(1, soc + lightRate * (change - now));
            return double.IsInfinity(exit) ? soc : System.Math.Max(0, System.Math.Min(soc, atEntry + shadowRate * (exit - change)));
        }

        double Next(IVehiclePath path, bool sunlit, double from, double horizon)
        {
            var signal = new Lit(_sunlight, path);
            double step = System.Math.Min(path.SampleStep(_search.SamplesPerRevolution), _search.MaxSampleStep);
            return TransitionSearch.First(ref signal, sunlit ? 1 : 0, from, from + horizon, step, _search.Tolerance, out double at) ? at : double.PositiveInfinity;
        }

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
