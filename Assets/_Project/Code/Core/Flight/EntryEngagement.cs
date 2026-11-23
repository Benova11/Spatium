using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Planning;
using Spatium.Core.Prediction;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>ENTRY's first step: its memory — the target and the predicted interface — and the engage checks.</summary>
    public interface IEntryEngagement
    {
        /// <summary>The memory ENTRY starts from on <paramref name="vehicle"/> at <paramref name="now"/>.</summary>
        EntryMemory Start(IVehicleReader vehicle, double now);

        /// <summary>The first failing engage condition (UX §8.1): an atmosphere with a corridor, a heat shield, a path into the air, attitude control.</summary>
        ProgramRefusal Check(IVehicleReader vehicle);
    }

    /// <summary>
    /// The reference <see cref="IEntryEngagement"/>. The target (UX §7.3 "Recovery target … Optional: without one, ENTRY flies the nominal
    /// range"): the vehicle's target when it is a site on the body entered, else the landing point the entry read-out predicts on the
    /// current path (the interface point flown along the air-relative heading by the body's nominal range, <see cref="IEntryPredictor"/>),
    /// else — already inside the interface — the point below flown the nominal range along the heading. The path check is the conic's:
    /// its periapsis under the interface radius (or the vehicle already inside it).
    /// </summary>
    public sealed class EntryEngagement : IEntryEngagement
    {
        const int MaxPatches = 3;

        readonly ITrajectoryPredictor _predictor;
        readonly IEntryPredictor _entry;
        readonly IFlightPlanReader _plans;
        readonly IBodyCatalog _bodies;
        readonly IBodyFrames _frames;
        readonly IEntryReadouts _readouts;
        readonly IAttitudeAuthority _authority;
        readonly TrajectoryPrediction _prediction = new TrajectoryPrediction();
        readonly EntryPrediction _read = new EntryPrediction();

        public EntryEngagement(ITrajectoryPredictor predictor, IEntryPredictor entry, IFlightPlanReader plans, IBodyCatalog bodies, IBodyFrames frames,
            IEntryReadouts readouts, IAttitudeAuthority authority)
        {
            _predictor = predictor;
            _entry = entry;
            _plans = plans;
            _bodies = bodies;
            _frames = frames;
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
            if (vehicle.Position.Magnitude > interfaceRadius && Periapsis(vehicle.State, definition.GravitationalParameter) > interfaceRadius)
            {
                return ProgramRefusal.Of(ProgramRefusalKind.NoEntry);
            }

            return _authority.HasAuthority(vehicle.Id) ? ProgramRefusal.None : ProgramRefusal.Of(ProgramRefusalKind.NoAttitudeControl);
        }

        public EntryMemory Start(IVehicleReader vehicle, double now)
        {
            BodyId body = vehicle.ReferenceBody;
            var memory = new EntryMemory
            {
                Phase = ProgramPhase.EntryPrep,
                Body = body,
                CaptureTime = double.NaN,
                InterfaceTime = double.NaN,
                NextSolve = double.NegativeInfinity,
                PredictedLatitude = double.NaN,
                PredictedLongitude = double.NaN,
            };

            _predictor.Predict(body, vehicle.State, now, MaxPatches, 2 * 86400.0, _prediction);
            _entry.Predict(_prediction, _read);
            if (_read.HasEntry && _read.Body == body)
            {
                memory.InterfaceTime = _read.InterfaceTime;
            }

            PlanTarget target = _plans.TargetOf(vehicle.Id);
            GeodeticCoordinate aim;
            if (target.IsSite && target.Body == body)
            {
                aim = new GeodeticCoordinate(target.Latitude, target.Longitude, 0);
            }
            else if (_read.HasEntry && _read.HasLandingPoint && _read.Body == body)
            {
                aim = _read.LandingPoint;
            }
            else
            {
                aim = NominalFromHere(vehicle, now);
            }

            memory.TargetLatitude = aim.Latitude;
            memory.TargetLongitude = aim.Longitude;
            return memory;
        }

        /// <summary>The point below flown the body's nominal range along the air-relative heading (engaged inside the interface).</summary>
        GeodeticCoordinate NominalFromHere(IVehicleReader vehicle, double now)
        {
            BodyId body = vehicle.ReferenceBody;
            CelestialBodyDefinition definition = _bodies.Get(body);
            GeodeticCoordinate where = _frames.ToGeodetic(body, vehicle.Position, now);
            QuaternionD local = _frames.LocalFrameToInertial(body, where, now);
            Vector3d air = vehicle.Velocity - _frames.RotationVelocityAt(body, vehicle.Position);
            double heading = System.Math.Atan2(Vector3d.Dot(air, local.Rotate(Vector3d.UnitX)), Vector3d.Dot(air, local.Rotate(Vector3d.UnitY)));
            EntryFootprint footprint = definition.Atmosphere.Entry.Footprint;
            double range = footprint != null ? footprint.NominalRange : 0.0;
            return GreatCircle.Destination(where, heading, range / definition.Radius);
        }

        static double Periapsis(Orbits.StateVector state, double mu)
        {
            double r = state.Position.Magnitude;
            double energy = 0.5 * state.Velocity.SqrMagnitude - mu / r;
            double h = Vector3d.Cross(state.Position, state.Velocity).Magnitude;
            double e = System.Math.Sqrt(System.Math.Max(0.0, 1.0 + 2.0 * energy * h * h / (mu * mu)));
            return h * h / (mu * (1.0 + e));
        }
    }
}
