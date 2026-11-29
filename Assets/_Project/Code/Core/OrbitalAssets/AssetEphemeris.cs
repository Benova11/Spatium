using System;
using System.Collections.Generic;
using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Orbits;

namespace Spatium.Core.OrbitalAssets
{
    /// <summary>
    /// The reference <see cref="IAssetEphemeris"/>: each record's elements placed by the one Kepler solver (<see cref="IOrbitMath"/>,
    /// the solver a vehicle on rails and the bodies use), after the <see cref="ISecularDrift"/> has turned them — the argument of
    /// periapsis and the mean anomaly advanced in the plane, then the whole orbit turned about the body's pole by the node's drift.
    /// With <see cref="NoSecularDrift"/> that is exactly <see cref="IOrbitMath.StateFromElements"/>. Stateless between calls and
    /// allocation-free; one Kepler solve per record.
    /// </summary>
    public sealed class AssetEphemeris : IAssetEphemeris
    {
        readonly IOrbitalAssetReader _assets;
        readonly IBodyCatalog _catalog;
        readonly IOrbitMath _orbits;
        readonly IBodyFrames _frames;
        readonly ISecularDrift _drift;

        public AssetEphemeris(IOrbitalAssetReader assets, IBodyCatalog catalog, IOrbitMath orbits, IBodyFrames frames, ISecularDrift drift)
        {
            _assets = assets ?? throw new ArgumentNullException(nameof(assets));
            _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
            _orbits = orbits ?? throw new ArgumentNullException(nameof(orbits));
            _frames = frames ?? throw new ArgumentNullException(nameof(frames));
            _drift = drift ?? throw new ArgumentNullException(nameof(drift));
        }

        public StateVector StateAt(OrbitalAssetId id, double time) => StateOf(Find(id), time);

        public StateVector StateOf(OrbitalAssetRecord record, double time) => State(record, _catalog.Get(record.Body), time);

        public void StatesAt(IReadOnlyList<OrbitalAssetRecord> records, double time, StateVector[] states)
        {
            int count = records.Count;
            RequireRoom(count, states?.Length ?? 0, nameof(states));

            // Most batches are one body's: look its definition up once per run of records, not per record.
            CelestialBodyDefinition body = null;
            for (int i = 0; i < count; i++)
            {
                OrbitalAssetRecord record = records[i];
                if (body == null || body.Id != record.Body)
                {
                    body = _catalog.Get(record.Body);
                }

                states[i] = State(record, body, time);
            }
        }

        public GeodeticCoordinate SubPointAt(OrbitalAssetId id, double time) => SubPointOf(Find(id), time);

        public GeodeticCoordinate SubPointOf(OrbitalAssetRecord record, double time) =>
            _frames.ToGeodetic(record.Body, StateOf(record, time).Position, time);

        public void SubPointsAt(IReadOnlyList<OrbitalAssetRecord> records, double time, GeodeticCoordinate[] points)
        {
            int count = records.Count;
            RequireRoom(count, points?.Length ?? 0, nameof(points));

            CelestialBodyDefinition body = null;
            for (int i = 0; i < count; i++)
            {
                OrbitalAssetRecord record = records[i];
                if (body == null || body.Id != record.Body)
                {
                    body = _catalog.Get(record.Body);
                }

                points[i] = _frames.ToGeodetic(record.Body, State(record, body, time).Position, time);
            }
        }

        StateVector State(OrbitalAssetRecord record, CelestialBodyDefinition body, double time)
        {
            OrbitalElements elements = record.Elements;
            double mu = body.GravitationalParameter;
            SecularRates rates = _drift.RatesOf(body, elements);
            if (rates.IsNone)
            {
                return _orbits.StateFromElements(elements, mu, time);
            }

            double dt = time - elements.Epoch;
            var turned = new OrbitalElements(
                elements.SemiMajorAxis,
                elements.Eccentricity,
                elements.Inclination,
                elements.LongitudeOfAscendingNode,
                MathD.WrapTwoPi(elements.ArgumentOfPeriapsis + rates.ApsisRate * dt),
                elements.MeanAnomalyAtEpoch + rates.MeanAnomalyRate * dt,
                elements.Epoch);
            StateVector inPlane = _orbits.StateFromElements(turned, mu, time);

            // The node moves along the body's equator: the whole orbit turns about the pole (not about the ecliptic's Z the elements use).
            QuaternionD about = QuaternionD.AxisAngle(body.RotationAxis, System.Math.IEEERemainder(rates.NodeRate * dt, MathD.TwoPi));
            return new StateVector(about.Rotate(inPlane.Position), about.Rotate(inPlane.Velocity));
        }

        OrbitalAssetRecord Find(OrbitalAssetId id)
        {
            if (!_assets.TryGet(id, out OrbitalAssetRecord record))
            {
                throw new KeyNotFoundException($"No orbital asset {id}.");
            }

            return record;
        }

        static void RequireRoom(int needed, int length, string name)
        {
            if (length < needed)
            {
                throw new ArgumentException($"The buffer holds {length}, {needed} records were asked for.", name);
            }
        }
    }
}
