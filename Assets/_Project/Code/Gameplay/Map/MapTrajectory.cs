using System.Collections.Generic;
using Spatium.Core.Bodies;
using Spatium.Core.Orbits;
using Spatium.Core.Prediction;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Gameplay.Map
{
    /// <inheritdoc />
    public sealed class MapTrajectory : IMapTrajectory
    {
        readonly IUniverseReader _universe;
        readonly ITrajectoryPredictor _predictor;
        readonly ITrajectorySampler _sampler;
        readonly IOrbitMath _orbits;
        readonly IBodyCatalog _bodies;
        readonly MapSettings _settings;
        readonly List<MapPatch> _patches = new List<MapPatch>();
        readonly List<IMapPatch> _readOnly = new List<IMapPatch>();
        readonly TrajectoryPrediction _prediction = new TrajectoryPrediction();

        public MapTrajectory(IUniverseReader universe, ITrajectoryPredictor predictor, ITrajectorySampler sampler,
            IOrbitMath orbits, IBodyCatalog bodies, MapSettings settings)
        {
            _universe = universe;
            _predictor = predictor;
            _sampler = sampler;
            _orbits = orbits;
            _bodies = bodies;
            _settings = settings;
        }

        public IReadOnlyList<IMapPatch> Patches => _readOnly;

        public int PatchCount { get; private set; }

        public double Time { get; private set; }

        public void Refresh()
        {
            PatchCount = 0;
            Time = _universe.Time;
            if (!_universe.TryGetActiveVehicle(out IVehicleReader vehicle) || vehicle.Situation == Situation.Destroyed)
            {
                return;
            }

            TrajectoryPrediction prediction = _prediction;
            _predictor.Predict(vehicle.ReferenceBody, vehicle.State, Time, _settings.MaxPatches, _settings.PredictionHorizonSeconds, prediction);

            for (int i = 0; i < prediction.Patches.Count; i++)
            {
                TrajectoryPatch source = prediction.Patches[i];
                if (_patches.Count <= i)
                {
                    var created = new MapPatch(_settings.SamplesPerPatch);
                    _patches.Add(created);
                    _readOnly.Add(created);
                }

                MapPatch patch = _patches[i];
                CelestialBodyDefinition body = _bodies.Get(source.Body);
                patch.Body = source.Body;
                patch.Count = _settings.SamplesPerPatch;
                patch.End = source.End;
                patch.Closed = source.End == TrajectoryPatchEnd.ClosedOrbit;
                patch.EndPoint = source.EndState.Position;
                patch.EndTime = source.EndTime;
                _sampler.Sample(source, patch.PointBuffer, patch.Count);

                // Apsides are shown on the patch the vehicle is on now, when the orbit has them. Passage times are
                // absolute, so they do not go stale between refreshes at high warp.
                patch.HasApsides = i == 0 && source.Elements.IsElliptic;
                if (patch.HasApsides)
                {
                    double mu = body.GravitationalParameter;
                    patch.Periapsis = _orbits.PositionAtTrueAnomaly(source.Elements, 0.0);
                    patch.Apoapsis = _orbits.PositionAtTrueAnomaly(source.Elements, System.Math.PI);
                    patch.PeriapsisAltitude = _orbits.PeriapsisRadius(source.Elements) - body.Radius;
                    patch.ApoapsisAltitude = _orbits.ApoapsisRadius(source.Elements) - body.Radius;
                    patch.PeriapsisTime = Time + _orbits.TimeToPeriapsis(vehicle.State, mu);
                    patch.ApoapsisTime = Time + _orbits.TimeToApoapsis(vehicle.State, mu);
                    patch.Period = _orbits.Period(source.Elements, mu);
                }
                else
                {
                    patch.Period = double.NaN;
                }
            }

            PatchCount = prediction.Patches.Count;
        }
    }
}
