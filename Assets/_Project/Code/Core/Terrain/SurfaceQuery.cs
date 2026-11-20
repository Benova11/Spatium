using Spatium.Core.Bodies;
using Spatium.Core.Math;

namespace Spatium.Core.Terrain
{
    /// <summary>The reference <see cref="ISurfaceQuery"/> over <see cref="ITerrainModel"/> and the body frames. Allocation-free.</summary>
    public sealed class SurfaceQuery : ISurfaceQuery
    {
        /// <summary>The longest march step along a segment, m (≈ one LDEM_16 cell is 1.9 km; the regional tile's 118 m).</summary>
        public const double MarchStep = 50.0;

        /// <summary>The most march samples per segment (a longer segment marches in coarser steps).</summary>
        public const int MaxMarchSamples = 4096;

        /// <summary>Bisection halvings after the bracketing step (2⁻⁴⁰ of a step).</summary>
        const int Bisections = 40;

        readonly IBodyFrames _frames;
        readonly ITerrainModel _terrain;

        public SurfaceQuery(IBodyFrames frames, ITerrainModel terrain)
        {
            _frames = frames;
            _terrain = terrain;
        }

        public double AltitudeAboveGround(BodyId body, Vector3d bciPosition, double time)
        {
            GeodeticCoordinate where = _frames.ToGeodetic(body, bciPosition, time);
            return where.Altitude - _terrain.HeightAt(body, where);
        }

        public bool TryIntersect(BodyId body, Vector3d from, Vector3d to, double time, out double fraction)
        {
            fraction = 0;
            double length = (to - from).Magnitude;
            int samples = (int)System.Math.Min(MaxMarchSamples, System.Math.Max(1.0, System.Math.Ceiling(length / MarchStep)));
            double previous = AltitudeAboveGround(body, from, time);
            if (previous <= 0)
            {
                return true;
            }

            for (int i = 1; i <= samples; i++)
            {
                double s = (double)i / samples;
                double current = AltitudeAboveGround(body, Vector3d.Lerp(from, to, s), time);
                if (current <= 0)
                {
                    double lo = (double)(i - 1) / samples, hi = s;
                    for (int k = 0; k < Bisections; k++)
                    {
                        double mid = 0.5 * (lo + hi);
                        if (AltitudeAboveGround(body, Vector3d.Lerp(from, to, mid), time) <= 0)
                        {
                            hi = mid;
                        }
                        else
                        {
                            lo = mid;
                        }
                    }

                    fraction = hi;
                    return true;
                }
            }

            return false;
        }
    }
}
