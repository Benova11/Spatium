using Spatium.Core.Bodies;
using Spatium.Core.Orbits;
using Spatium.Core.Terrain;

namespace Spatium.Core.Prediction
{
    /// <summary>
    /// The reference <see cref="IImpactSearch"/> (the method is stated on the interface). The sampled window runs from where
    /// the arc first comes down to the band's top to where it next climbs back out (at most one revolution, the horizon at the
    /// latest); a crossing between samples narrower than the spacing can be missed (the documented resolution).
    /// </summary>
    public sealed class ImpactSearch : IImpactSearch
    {
        const int MaxIterations = 200;

        /// <summary>A clearance this small (m) is the ground.</summary>
        const double ClearanceTolerance = 1e-6;

        readonly IBodyCatalog _catalog;
        readonly IBodyFrames _frames;
        readonly ITerrainModel _terrain;
        readonly IOrbitMath _orbitMath;
        readonly PredictionSettings _settings;

        public ImpactSearch(IBodyCatalog catalog, IBodyFrames frames, ITerrainModel terrain, IOrbitMath orbitMath, PredictionSettings settings)
        {
            _catalog = catalog;
            _frames = frames;
            _terrain = terrain;
            _orbitMath = orbitMath;
            _settings = settings;
        }

        public bool TryFind(BodyId body, StateVector state, double time, double horizon, double timeTolerance, out double impactTime)
        {
            impactTime = double.NaN;
            if (!(horizon >= 0))
            {
                return false;
            }

            CelestialBodyDefinition definition = _catalog.Get(body);
            double mu = definition.GravitationalParameter;
            double latitude = OrbitLatitudeBand.MaxLatitude(state, definition.RotationAxis);
            double top = definition.Radius + _terrain.MaxHeightInBand(body, -latitude, latitude);
            if (double.IsNaN(top) || double.IsNegativeInfinity(top))
            {
                return false;
            }

            // t1: the arc at or below the band's top.
            double t1 = 0.0;
            if (state.Position.Magnitude > top &&
                !(_orbitMath.TryGetTimeToRadius(state, mu, top, RadialDirection.Inward, out t1) && t1 <= horizon))
            {
                return false;
            }

            StateVector entry = t1 > 0 ? _orbitMath.Propagate(state, mu, t1) : state;
            if (Clearance(body, definition.Radius, entry, time + t1) < 0)
            {
                impactTime = time + t1;
                return true;
            }

            // t2: back out over the top (or one revolution, or the horizon).
            double t2 = horizon;
            if (_orbitMath.TryGetTimeToRadius(entry, mu, top, RadialDirection.Outward, out double climb) && climb > 0)
            {
                t2 = System.Math.Min(t2, t1 + climb);
            }

            double r = entry.Position.Magnitude;
            double alpha = 2.0 / r - entry.Velocity.SqrMagnitude / mu;
            if (alpha > 0)
            {
                t2 = System.Math.Min(t2, t1 + 2.0 * System.Math.PI / System.Math.Sqrt(mu * alpha * alpha * alpha));
            }

            double span = t2 - t1;
            if (!(span > 0))
            {
                return false;
            }

            double speed = System.Math.Max(entry.Velocity.Magnitude, 1e-3);
            int samples = (int)System.Math.Min(_settings.MaxTerrainSamples, System.Math.Max(1.0, System.Math.Ceiling(span * speed / _settings.TerrainSampleSpacing)));
            double step = span / samples;
            double previous = 0.0;
            for (int i = 1; i <= samples; i++)
            {
                double dt = i == samples ? span : i * step;
                StateVector here = _orbitMath.Propagate(entry, mu, dt);
                if (Clearance(body, definition.Radius, here, time + t1 + dt) < 0)
                {
                    impactTime = time + t1 + Refine(body, definition.Radius, entry, mu, time + t1, previous, dt, timeTolerance);
                    return true;
                }

                previous = dt;
            }

            return false;
        }

        /// <summary>r − (R + h(lat, lon)) at <paramref name="time"/>, m (negative underground).</summary>
        double Clearance(BodyId body, double radius, StateVector state, double time)
        {
            GeodeticCoordinate where = _frames.ToGeodetic(body, state.Position, time);
            return state.Position.Magnitude - (radius + _terrain.HeightAt(body, where));
        }

        /// <summary>
        /// Root of the clearance in [a, b] (clear at a, underground at b) from <paramref name="from"/> at <paramref name="time"/>:
        /// Illinois-modified regula falsi (bracketing, superlinear on smooth ground, still convergent on steps), until the bracket
        /// is within the tolerance or the clearance within <see cref="ClearanceTolerance"/>.
        /// </summary>
        double Refine(BodyId body, double radius, StateVector from, double mu, double time, double a, double b, double tolerance)
        {
            double fa = Clearance(body, radius, _orbitMath.Propagate(from, mu, a), time + a);
            double fb = Clearance(body, radius, _orbitMath.Propagate(from, mu, b), time + b);
            int side = 0;
            for (int i = 0; i < MaxIterations && b - a > tolerance; i++)
            {
                double x = fa != fb ? b - fb * (b - a) / (fb - fa) : 0.5 * (a + b);
                if (!(x > a && x < b))
                {
                    x = 0.5 * (a + b);
                }

                double fx = Clearance(body, radius, _orbitMath.Propagate(from, mu, x), time + x);
                if (System.Math.Abs(fx) <= ClearanceTolerance)
                {
                    return x;
                }

                if (fx < 0)
                {
                    b = x;
                    fb = fx;
                    if (side == -1)
                    {
                        fa *= 0.5;
                    }

                    side = -1;
                }
                else
                {
                    a = x;
                    fa = fx;
                    if (side == 1)
                    {
                        fb *= 0.5;
                    }

                    side = 1;
                }
            }

            return b;
        }
    }
}
