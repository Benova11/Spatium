using System;
using System.Collections.Generic;
using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Orbits;

namespace Spatium.Core.OrbitalAssets
{
    /// <summary>
    /// The reference <see cref="IAssetCoverage"/>. For a ground point at g (unit up û = g/|g|) and an asset at r, both in the body's
    /// inertial frame, the elevation ε satisfies sin ε = (r − g)·û / |r − g|. One <see cref="IAssetEphemeris.StatesAt"/> and one
    /// <see cref="IBodyFrames.SurfacePositions"/> per call (where a ground point stands is the frames' rule, not restated here), then
    /// points × assets dot products.
    /// </summary>
    public sealed class AssetCoverage : IAssetCoverage
    {
        readonly IAssetEphemeris _ephemeris;
        readonly IBodyFrames _frames;

        /// <summary>The ground points' positions of the last batch (scratch, never state: overwritten by every call; grown, never shrunk).</summary>
        Vector3d[] _ground = Array.Empty<Vector3d>();

        public AssetCoverage(IAssetEphemeris ephemeris, IBodyFrames frames)
        {
            _ephemeris = ephemeris ?? throw new ArgumentNullException(nameof(ephemeris));
            _frames = frames ?? throw new ArgumentNullException(nameof(frames));
        }

        public double ElevationOf(OrbitalAssetRecord record, GeodeticCoordinate point, double time)
        {
            Vector3d ground = _frames.SurfacePosition(record.Body, point, time);
            Vector3d line = _ephemeris.StateOf(record, time).Position - ground;
            return System.Math.Asin(MathD.Clamp(Vector3d.Dot(line, ground) / (line.Magnitude * ground.Magnitude), -1.0, 1.0));
        }

        public double CoveredFraction(BodyId body, IReadOnlyList<OrbitalAssetRecord> records, IReadOnlyList<GeodeticCoordinate> points,
            double minimumElevation, double time, StateVector[] scratch)
        {
            int pointCount = points.Count;
            if (pointCount == 0)
            {
                return 0.0;
            }

            // Every state once, then this body's packed to the front of the caller's buffer.
            _ephemeris.StatesAt(records, time, scratch);
            int assets = 0;
            for (int i = 0; i < records.Count; i++)
            {
                if (records[i].Body == body)
                {
                    scratch[assets++] = scratch[i];
                }
            }

            if (_ground.Length < pointCount)
            {
                _ground = new Vector3d[pointCount];
            }

            _frames.SurfacePositions(body, points, time, _ground);
            double sinMinimum = System.Math.Sin(minimumElevation);
            int covered = 0;
            for (int p = 0; p < pointCount; p++)
            {
                // sin ε ≥ sin ε_min, both sides times |g|: (r − g)·g ≥ sin ε_min · |r − g| · |g|.
                Vector3d ground = _ground[p];
                double distance = ground.Magnitude;
                for (int a = 0; a < assets; a++)
                {
                    Vector3d line = scratch[a].Position - ground;
                    double rise = Vector3d.Dot(line, ground);
                    if (rise >= sinMinimum * line.Magnitude * distance)
                    {
                        covered++;
                        break;
                    }
                }
            }

            return (double)covered / pointCount;
        }
    }
}
