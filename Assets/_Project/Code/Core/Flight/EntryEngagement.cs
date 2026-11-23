using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Orbits;
using Spatium.Core.Planning;
using Spatium.Core.Prediction;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>ENTRY's first step: its memory — the target and the predicted interface — and the engage checks.</summary>
    public interface IEntryEngagement
    {
        /// <summary>The memory ENTRY starts from on <paramref name="vehicle"/> at <paramref name="now"/>, <paramref name="kept"/> the last run's aim (none: <c>default</c>).</summary>
        EntryMemory Start(IVehicleReader vehicle, in EntryAim kept, double now);

        /// <summary>The first failing engage condition (UX §8.1): an atmosphere with a corridor, a heat shield, a path into the air, attitude control.</summary>
        ProgramRefusal Check(IVehicleReader vehicle);
    }

    /// <summary>
    /// The reference <see cref="IEntryEngagement"/>. The target (UX §7.3 "Recovery target … Optional: without one, ENTRY flies the nominal
    /// range"): the vehicle's target when it is a site on the body entered; else, already inside the interface, the aim the last ENTRY run
    /// kept (a take-over and re-engage, S5 T9 review C6); else the landing point the entry read-out predicts on the current path (the
    /// interface point flown along the air-relative heading by the body's nominal range, <see cref="IEntryPredictor"/>); else — inside the
    /// interface with nothing known — none yet: <see cref="EntryMemory.AimFromHere"/>, CAPTURE aims where the footprint's middle bank
    /// lands. The path check is the conic's: its periapsis under the interface radius (or the vehicle already inside it).
    /// </summary>
    public sealed class EntryEngagement : IEntryEngagement
    {
        const int MaxPatches = 3;

        readonly ITrajectoryPredictor _predictor;
        readonly IEntryPredictor _entry;
        readonly IFlightPlanReader _plans;
        readonly IBodyCatalog _bodies;
        readonly IOrbitMath _orbits;
        readonly IEntryReadouts _readouts;
        readonly IAttitudeAuthority _authority;
        readonly TrajectoryPrediction _prediction = new TrajectoryPrediction();
        readonly EntryPrediction _read = new EntryPrediction();

        public EntryEngagement(ITrajectoryPredictor predictor, IEntryPredictor entry, IFlightPlanReader plans, IBodyCatalog bodies, IOrbitMath orbits,
            IEntryReadouts readouts, IAttitudeAuthority authority)
        {
            _predictor = predictor;
            _entry = entry;
            _plans = plans;
            _bodies = bodies;
            _orbits = orbits;
            _readouts = readouts;
            _authority = authority;
        }

        public ProgramRefusal Check(IVehicleReader vehicle)
        {
            BodyId body = vehicle.ReferenceBody;
            CelestialBodyDefinition definition = _bodies.Get(body);
            EntryCorridor corridor = definition.Atmosphere.Entry;
            if (!corridor.Exists)
            {
                return ProgramRefusal.Of(ProgramRefusalKind.NoAtmosphere, double.NaN, double.NaN, body);
            }

            if (!_readouts.TryGet(vehicle.Id, out EntryReadout readout) || !readout.HasShield)
            {
                return ProgramRefusal.Of(ProgramRefusalKind.NoHeatShield);
            }

            double interfaceRadius = definition.Radius + corridor.InterfaceAltitude;
            if (vehicle.Position.Magnitude > interfaceRadius
                && _orbits.PeriapsisRadius(_orbits.ElementsFromState(vehicle.State, definition.GravitationalParameter, 0.0)) > interfaceRadius)
            {
                return ProgramRefusal.Of(ProgramRefusalKind.NoEntry);
            }

            return _authority.HasAuthority(vehicle.Id) ? ProgramRefusal.None : ProgramRefusal.Of(ProgramRefusalKind.NoAttitudeControl);
        }

        public EntryMemory Start(IVehicleReader vehicle, in EntryAim kept, double now)
        {
            BodyId body = vehicle.ReferenceBody;
            CelestialBodyDefinition definition = _bodies.Get(body);
            var memory = new EntryMemory
            {
                Phase = ProgramPhase.EntryPrep,
                Body = body,
                CaptureTime = double.NaN,
                InterfaceTime = double.NaN,
                NextSolve = double.NegativeInfinity,
                PredictedLatitude = double.NaN,
                PredictedLongitude = double.NaN,
                TargetLatitude = double.NaN,
                TargetLongitude = double.NaN,
            };

            _predictor.Predict(body, vehicle.State, now, MaxPatches, 2 * 86400.0, _prediction);
            _entry.Predict(_prediction, _read);
            if (_read.HasEntry && _read.Body == body)
            {
                memory.InterfaceTime = _read.InterfaceTime;
            }

            bool inside = vehicle.Position.Magnitude <= definition.Radius + definition.Atmosphere.Entry.InterfaceAltitude;
            PlanTarget target = _plans.TargetOf(vehicle.Id);
            if (target.IsSite && target.Body == body)
            {
                Aim(ref memory, target.Latitude, target.Longitude);
            }
            else if (inside && kept.IsSet && kept.Body == body)
            {
                Aim(ref memory, kept.Latitude, kept.Longitude);
            }
            else if (_read.HasEntry && _read.HasLandingPoint && _read.Body == body)
            {
                Aim(ref memory, _read.LandingPoint.Latitude, _read.LandingPoint.Longitude);
            }
            else
            {
                memory.AimFromHere = true;
            }

            return memory;
        }

        static void Aim(ref EntryMemory memory, double latitude, double longitude)
        {
            memory.TargetLatitude = latitude;
            memory.TargetLongitude = longitude;
        }
    }
}
