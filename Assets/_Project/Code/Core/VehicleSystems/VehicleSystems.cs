using System;
using System.Collections.Generic;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Core.VehicleSystems
{
    /// <summary>
    /// The reference <see cref="IVehicleSystems"/>: walks a span in segments — each as long as every rule's rates stay constant (the
    /// smallest <see cref="IVehicleSystemRule.NextBreak"/>) — advancing the rules in table order over each. A forecast captures the rules'
    /// numbers (<see cref="ISystemStateCapture"/>: batteries, stores, cabins, tanks, the systems memory), walks ahead with the stop-making
    /// rules into a <see cref="SystemForecast"/> until the earliest stop is settled, and restores them: the same code as the advance, so
    /// the stop falls where the advance will meet the event. A forecast is a read: it puts the vehicle's mass cache back as it found it too
    /// (the walk drains tanks and refills the cache from forecast amounts; left behind, that future mass would be what
    /// <see cref="IMassProperties.AsBuilt"/> answers next, so a read-out's call — the HUD, a test's probe — would change the flight; T16). An advance always walks to the span's end; only a forecast is capped at
    /// <see cref="SystemsForecastSettings.MaxSegments"/>. Parity of a 10⁶× jump with 0.02 s steps is to rounding (summation order),
    /// not bit-exact (brief §9 numerics).
    /// </summary>
    public sealed class VehicleSystems : IVehicleSystems
    {
        readonly IVehicleSystemRule[] _rules;
        readonly IVehicleSystemRule[] _forecastRules;
        readonly IVehiclePaths _paths;
        readonly ISystemEventLog _log;
        readonly SystemsForecastSettings _settings;
        readonly SystemForecast _forecast;
        readonly KindWatch _watch = new KindWatch();
        readonly MassPropertiesCache _mass = new MassPropertiesCache();
        double[] _buffer = new double[64];

        public VehicleSystems(VehicleSystemRules rules, IVehiclePaths paths, ISystemEventLog log, SystemsForecastSettings settings)
        {
            if (rules == null) throw new ArgumentNullException(nameof(rules));
            _rules = Copy(rules.Rules, false);
            _forecastRules = Copy(rules.Rules, true);
            _paths = paths ?? throw new ArgumentNullException(nameof(paths));
            _log = log ?? throw new ArgumentNullException(nameof(log));
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _forecast = new SystemForecast(settings);
        }

        public void Advance(VehicleState vehicle, double time, double span)
        {
            if (vehicle.Situation == Situation.Destroyed || !(span > 0))
            {
                return;
            }

            // No segment cap here (S6 gate-4 S5): the advance always reaches the span's end — the state may never be left short of the
            // time it is stamped with. Every segment is at least a sliver long, so the walk ends; the cap bounds forecasts only.
            IVehiclePath path = _paths.For(vehicle, time);
            double t = time, end = time + span;
            while (t < end)
            {
                t += Segment(_rules, vehicle, path, t, end - t, _log);
            }
        }

        public bool NextStop(VehicleState vehicle, double time, double horizon, out SystemStop stop)
        {
            stop = default;
            if (vehicle.Situation == Situation.Destroyed || !(horizon > 0))
            {
                return false;
            }

            int used = Capture(vehicle);
            _forecast.Begin(time, horizon);
            IVehiclePath path = _paths.For(vehicle, time);
            double t = time, end = time + horizon + _settings.LongestLead;
            for (int n = 0; n < _settings.MaxSegments && t < end && !_forecast.Settled(t); n++)
            {
                t += Segment(_forecastRules, vehicle, path, t, end - t, _forecast);
            }

            Restore(vehicle, used);
            return _forecast.TryGetStop(out stop);
        }

        public bool NextEvent(VehicleState vehicle, double time, double horizon, VehicleSystemEventKind kind, out double at)
        {
            at = double.PositiveInfinity;
            if (vehicle.Situation == Situation.Destroyed || !(horizon > 0))
            {
                return false;
            }

            int used = Capture(vehicle);
            _watch.Kind = kind;
            _watch.At = double.PositiveInfinity;
            IVehiclePath path = _paths.For(vehicle, time);
            double t = time, end = time + horizon;
            for (int n = 0; n < _settings.MaxSegments && t < end && double.IsPositiveInfinity(_watch.At); n++)
            {
                t += Segment(_forecastRules, vehicle, path, t, end - t, _watch);
            }

            Restore(vehicle, used);
            at = _watch.At;
            return !double.IsPositiveInfinity(at);
        }

        /// <summary>One segment from <paramref name="t"/>: as long as every rule allows (at most <paramref name="left"/>); returns its length.</summary>
        double Segment(IVehicleSystemRule[] rules, VehicleState vehicle, IVehiclePath path, double t, double left, ISystemEventLog log)
        {
            var segment = new SystemSegment(vehicle, t, path);
            double dt = left;
            for (int r = 0; r < rules.Length; r++)
            {
                double next = rules[r].NextBreak(in segment, dt);
                if (next < dt)
                {
                    dt = next;
                }
            }

            // Never a zero-length loop: a break at the start itself is crossed by a sliver.
            dt = System.Math.Min(left, System.Math.Max(dt, 1e-6));
            // Every rule advances from the state at the segment's start: the readers of another rule's state (the bus: life support, the hold,
            // comms) advance before the rule that writes it (power: first in the table, so last here). A change one makes at the segment's end
            // (the bus dying, the crew lost) is the next segment's start.
            for (int r = rules.Length - 1; r >= 0; r--)
            {
                rules[r].Advance(in segment, dt, log);
            }

            return dt;
        }

        int Capture(VehicleState vehicle)
        {
            _mass.CopyFrom(vehicle.MassCache);
            int at = vehicle.Systems.Capture(Ensure(vehicle.Systems.CaptureLength), 0);
            for (int i = 0; i < vehicle.Parts.Count; i++)
            {
                List<IPartModuleState> modules = vehicle.Parts[i].Modules;
                for (int m = 0; m < modules.Count; m++)
                {
                    if (modules[m] is ISystemStateCapture capture)
                    {
                        Ensure(at + capture.CaptureLength);
                        at = capture.Capture(_buffer, at);
                    }
                }
            }

            return at;
        }

        void Restore(VehicleState vehicle, int used)
        {
            int at = vehicle.Systems.Restore(_buffer, 0);
            for (int i = 0; i < vehicle.Parts.Count && at < used; i++)
            {
                List<IPartModuleState> modules = vehicle.Parts[i].Modules;
                for (int m = 0; m < modules.Count; m++)
                {
                    if (modules[m] is ISystemStateCapture capture)
                    {
                        at = capture.Restore(_buffer, at);
                    }
                }
            }

            // The numbers are back bit for bit, so the cache as it was before the walk is exact again (valid or stale alike).
            vehicle.MassCache.CopyFrom(_mass);
        }

        sealed class KindWatch : ISystemEventLog
        {
            public VehicleSystemEventKind Kind;
            public double At;

            public void Add(in VehicleSystemEvent e)
            {
                if (e.Kind == Kind && e.Time < At)
                {
                    At = e.Time;
                }
            }
        }

        double[] Ensure(int size)
        {
            if (_buffer.Length < size)
            {
                Array.Resize(ref _buffer, System.Math.Max(size, _buffer.Length * 2));
            }

            return _buffer;
        }

        static IVehicleSystemRule[] Copy(IReadOnlyList<IVehicleSystemRule> rules, bool forecastOnly)
        {
            var list = new List<IVehicleSystemRule>();
            for (int i = 0; i < rules.Count; i++)
            {
                if (!forecastOnly || rules[i].ForecastsStops)
                {
                    list.Add(rules[i]);
                }
            }

            return list.ToArray();
        }
    }
}
