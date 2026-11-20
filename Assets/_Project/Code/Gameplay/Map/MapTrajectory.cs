using System.Collections.Generic;
using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Orbits;
using Spatium.Core.Prediction;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Gameplay.Map
{
    /// <summary>One sampled trajectory patch: points in its body's inertial frame.</summary>
    public sealed class MapPatch
    {
        public BodyId Body;
        public Vector3d[] Points;
        public int Count;
        public bool Closed;
        public TrajectoryPatchEnd End;
        public bool HasApsides;
        public Vector3d Periapsis;
        public Vector3d Apoapsis;
        public double PeriapsisAltitude;
        public double ApoapsisAltitude;
        public double TimeToPeriapsis;
        public double TimeToApoapsis;
        public Vector3d EndPoint;
        public double EndTime;
    }

    /// <summary>The active vehicle's predicted trajectory, sampled for drawing. Refreshed on request.</summary>
    public interface IMapTrajectory
    {
        IReadOnlyList<MapPatch> Patches { get; }

        int PatchCount { get; }

        /// <summary>Simulation time of the last refresh.</summary>
        double Time { get; }

        void Refresh();
    }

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

        public IReadOnlyList<MapPatch> Patches => _patches;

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

            TrajectoryPrediction prediction = _predictor.Predict(
                vehicle.ReferenceBody, vehicle.State, Time, _settings.MaxPatches, _settings.PredictionHorizonSeconds);

            for (int i = 0; i < prediction.Patches.Count; i++)
            {
                TrajectoryPatch source = prediction.Patches[i];
                if (_patches.Count <= i)
                {
                    _patches.Add(new MapPatch { Points = new Vector3d[_settings.SamplesPerPatch] });
                }

                MapPatch patch = _patches[i];
                CelestialBodyDefinition body = _bodies.Get(source.Body);
                patch.Body = source.Body;
                patch.Count = _settings.SamplesPerPatch;
                patch.End = source.End;
                patch.Closed = source.End == TrajectoryPatchEnd.ClosedOrbit;
                patch.EndPoint = source.EndState.Position;
                patch.EndTime = source.EndTime;
                _sampler.Sample(source, patch.Points, patch.Count);

                // Apsides are shown on the patch the vehicle is on now, when the orbit has them.
                patch.HasApsides = i == 0 && source.Elements.IsElliptic;
                if (patch.HasApsides)
                {
                    double mu = body.GravitationalParameter;
                    patch.Periapsis = _orbits.PositionAtTrueAnomaly(source.Elements, 0.0);
                    patch.Apoapsis = _orbits.PositionAtTrueAnomaly(source.Elements, System.Math.PI);
                    patch.PeriapsisAltitude = _orbits.PeriapsisRadius(source.Elements) - body.Radius;
                    patch.ApoapsisAltitude = _orbits.ApoapsisRadius(source.Elements) - body.Radius;
                    patch.TimeToPeriapsis = _orbits.TimeToPeriapsis(vehicle.State, mu);
                    patch.TimeToApoapsis = _orbits.TimeToApoapsis(vehicle.State, mu);
                }
            }

            PatchCount = prediction.Patches.Count;
        }
    }
}
