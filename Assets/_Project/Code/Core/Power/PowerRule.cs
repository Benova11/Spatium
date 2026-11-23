using Spatium.Core.Vehicles;
using Spatium.Core.VehicleSystems;

namespace Spatium.Core.Power
{
    /// <summary>
    /// Electrical power as a closed form (M6 brief §1 "warp-safe integration"): within a segment attitude, loads and the Sun are constant,
    /// so the bank's E' is; the segment ends at a shadow entry or exit (searched on the path), a wing coming to rest, the bank full, the
    /// floor (the bus drops: <see cref="VehicleSystemEventKind.BusDead"/>, and with it every load) or, dead, the restart level with net
    /// charge (<see cref="VehicleSystemEventKind.BusRestored"/>). On the pad (prelaunch) the vehicle is on ground power: full, nothing
    /// drawn from it. A vehicle without batteries has no power model and its bus is never down.
    /// </summary>
    public sealed class PowerRule : IVehicleSystemRule
    {
        readonly IPowerModel _model;
        readonly ISunlight _sunlight;
        readonly PowerSettings _settings;
        readonly SystemsForecastSettings _search;

        public PowerRule(IPowerModel model, ISunlight sunlight, PowerSettings settings, SystemsForecastSettings search)
        {
            _model = model;
            _sunlight = sunlight;
            _settings = settings;
            _search = search;
        }

        public bool ForecastsStops => true;

        public double NextBreak(in SystemSegment segment, double horizon)
        {
            VehicleState vehicle = segment.Vehicle;
            if (vehicle.Situation == Situation.Prelaunch)
            {
                return double.PositiveInfinity;
            }

            SunState sun = SunAt(in segment);
            PowerBalance balance = _model.Balance(vehicle, segment.Time, in sun);
            if (!balance.HasModel)
            {
                return double.PositiveInfinity;
            }

            double rate = _model.EnergyRate(in balance);
            double c = balance.Capacity, e = balance.Energy, next = double.PositiveInfinity;
            if (vehicle.Systems.BusUp && rate < 0)
            {
                next = System.Math.Max(0, e - _settings.Floor * c) / -rate;
            }
            else if (!vehicle.Systems.BusUp && rate > 0 && e < _settings.Restart * c)
            {
                next = (_settings.Restart * c - e) / rate;
            }

            if (rate > 0 && e < c)
            {
                next = System.Math.Min(next, (c - e) / rate);
            }

            if (balance.WingsAtRest > 0)
            {
                next = System.Math.Min(next, balance.WingsAtRest);
            }

            if (balance.Wings > 0)
            {
                var signal = new ShadowSignal(_sunlight, segment.Path);
                double step = System.Math.Min(segment.Path.SampleStep(_search.SamplesPerRevolution), _search.MaxSampleStep);
                double to = segment.Time + System.Math.Min(horizon, next);
                if (TransitionSearch.First(ref signal, sun.Sunlit ? 1 : 0, segment.Time, to, step, _search.Tolerance, out double at))
                {
                    next = System.Math.Min(next, at - segment.Time);
                }
            }

            return next;
        }

        public void Advance(in SystemSegment segment, double dt, ISystemEventLog log)
        {
            VehicleState vehicle = segment.Vehicle;
            VehicleSystemsState systems = vehicle.Systems;
            // Light or shadow from the segment's start (a transition starts a segment); the Sun's direction and flux at its midpoint (brief §1 step 1).
            SunState start = SunAt(in segment);
            double middle = segment.Time + 0.5 * dt;
            SunState mid = _sunlight.At(segment.Path.Body, segment.Path.PositionAt(middle), middle);
            var sun = new SunState(start.Sunlit, start.ShadowBody, mid.Direction, mid.Flux);
            PowerBalance balance = _model.Balance(vehicle, segment.Time, in sun);
            if (!balance.HasModel)
            {
                return;
            }

            if (balance.Wings > 0)
            {
                int lit = sun.Sunlit ? 1 : 0;
                if (systems.Sunlit >= 0 && systems.Sunlit != lit)
                {
                    log.Add(new VehicleSystemEvent(segment.Time, vehicle.Id, lit == 1 ? VehicleSystemEventKind.EclipseExited : VehicleSystemEventKind.EclipseEntered,
                        body: sun.ShadowBody));
                }

                systems.Sunlit = lit;
                int edgeOn = EdgeOn(in balance, sun.Sunlit) ? 1 : 0;
                if (edgeOn == 1 && systems.EdgeOn != 1 && vehicle.Situation != Situation.Prelaunch)
                {
                    log.Add(new VehicleSystemEvent(segment.Time, vehicle.Id, VehicleSystemEventKind.WingsEdgeOn, balance.BestSine));
                }

                systems.EdgeOn = edgeOn;
            }

            if (vehicle.Situation == Situation.Prelaunch)
            {
                _model.Store(vehicle, balance.Capacity);
                systems.BusUp = true;
                return;
            }

            double c = balance.Capacity;
            double rate = _model.EnergyRate(in balance);
            double e = System.Math.Min(c, System.Math.Max(0, balance.Energy + rate * dt));
            double floor = _settings.Floor * c, restart = _settings.Restart * c, end = segment.Time + dt;
            if (systems.BusUp && rate < 0 && e <= floor * (1 + 1e-12) + 1e-9)
            {
                e = System.Math.Max(e, floor);
                systems.BusUp = false;
                systems.BusDeadAt = end;
                systems.BusDeadCause = Cause(in balance);
                log.Add(new VehicleSystemEvent(end, vehicle.Id, VehicleSystemEventKind.BusDead, e / c, (int)systems.BusDeadCause));
            }
            else if (!systems.BusUp && rate > 0 && e >= restart * (1 - 1e-12) - 1e-9)
            {
                systems.BusUp = true;
                log.Add(new VehicleSystemEvent(end, vehicle.Id, VehicleSystemEventKind.BusRestored, e / c));
            }

            _model.Store(vehicle, e);
            if (e / c < systems.MinimumStateOfCharge)
            {
                systems.MinimumStateOfCharge = e / c;
                systems.MinimumStateOfChargeAt = end;
            }
        }

        /// <summary>Sunlit, wings out, and the load above what they give because of incidence (sin ψ under the edge-on level).</summary>
        bool EdgeOn(in PowerBalance balance, bool sunlit) => balance.EdgeOn(sunlit, _settings.EdgeOnSine);

        SunState SunAt(in SystemSegment segment) => _sunlight.At(segment.Path.Body, segment.Path.PositionAt(segment.Time), segment.Time);

        PowerShortfall Cause(in PowerBalance balance)
        {
            if (balance.Wings == 0)
            {
                return PowerShortfall.BatteryAlone;
            }

            if (balance.WingsDeployed == 0)
            {
                return PowerShortfall.WingsStowed;
            }

            return balance.Generation <= 0 || balance.BestSine < _settings.EdgeOnSine ? PowerShortfall.WingsEdgeOn : PowerShortfall.LoadAboveGeneration;
        }

        /// <summary>Sunlit (1) or not (0) along the path.</summary>
        struct ShadowSignal : ITimeSignal
        {
            readonly ISunlight _sunlight;
            readonly IVehiclePath _path;

            public ShadowSignal(ISunlight sunlight, IVehiclePath path)
            {
                _sunlight = sunlight;
                _path = path;
            }

            public int StateAt(double time) => _sunlight.At(_path.Body, _path.PositionAt(time), time).Sunlit ? 1 : 0;
        }
    }
}
