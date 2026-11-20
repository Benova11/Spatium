using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Orbits;

namespace Spatium.Core.Prediction
{
    /// <summary>
    /// The reference <see cref="IClosestApproachSearch"/> (brief §C "Closest approach": scan on ḋ = (Δr·Δv)/|Δr|, then
    /// bisection on ḋ = 0). The vehicle is propagated from a chunk start every <see cref="ChunkSamples"/> samples so each
    /// Kepler solve spans at most one chunk (as <c>PatchedConicsGravityModel</c> does); the target comes from the ephemeris in
    /// the arc body's frame, so any body works (a child, a sibling, the parent).
    /// </summary>
    public sealed class ClosestApproachSearch : IClosestApproachSearch
    {
        const int ChunkSamples = 10_000;
        const int MaxBisections = 200;

        readonly IBodyCatalog _catalog;
        readonly IEphemeris _ephemeris;
        readonly IOrbitMath _orbitMath;
        readonly PredictionSettings _settings;

        public ClosestApproachSearch(IBodyCatalog catalog, IEphemeris ephemeris, IOrbitMath orbitMath, PredictionSettings settings)
        {
            _catalog = catalog;
            _ephemeris = ephemeris;
            _orbitMath = orbitMath;
            _settings = settings;
        }

        public bool TryFind(BodyId referenceBody, StateVector state, double time, double duration, BodyId target, double timeTolerance, out ClosestApproach approach)
        {
            approach = default;
            if (target.IsNone || target == referenceBody || !_catalog.Contains(target) || !(duration > 0))
            {
                return false;
            }

            double mu = _catalog.Get(referenceBody).GravitationalParameter;
            double step = ScanStep(_catalog.Get(target), state, mu);
            int samples = (int)System.Math.Min(_settings.MaxScanSamples, System.Math.Ceiling(duration / step));
            step = duration / System.Math.Max(1, samples);

            var scan = new Scan(this, referenceBody, target, state, mu, time, step * ChunkSamples);
            approach = scan.At(0.0);
            ClosestApproach last = scan.At(duration);
            if (last.Distance < approach.Distance)
            {
                approach = last;
            }

            double prevDt = 0.0;
            double prevRate = Rate(scan.At(0.0));
            for (int i = 1; i <= samples; i++)
            {
                double dt = i == samples ? duration : i * step;
                ClosestApproach here = scan.At(dt);
                double rate = Rate(here);
                if (prevRate < 0 && rate >= 0)
                {
                    ClosestApproach minimum = Refine(ref scan, prevDt, dt, timeTolerance);
                    if (minimum.Distance < approach.Distance)
                    {
                        approach = minimum;
                    }
                }

                prevDt = dt;
                prevRate = rate;
            }

            return true;
        }

        /// <summary>1/<see cref="PredictionSettings.ScanStepsPerOrbit"/> of the shorter of the target's period and the vehicle's 2π√(|a|³/μ).</summary>
        double ScanStep(CelestialBodyDefinition target, StateVector state, double mu)
        {
            double scale = double.PositiveInfinity;
            if (!target.IsRoot)
            {
                double a = target.Orbit.SemiMajorAxis;
                double parentMu = _catalog.Get(target.Parent).GravitationalParameter;
                scale = MathD.TwoPi * System.Math.Sqrt(a * a * a / (parentMu + target.GravitationalParameter));
            }

            double r = state.Position.Magnitude;
            double alpha = System.Math.Abs(2.0 / r - state.Velocity.SqrMagnitude / mu);
            double vehicle = alpha * r > 1e-6 ? MathD.TwoPi / System.Math.Sqrt(mu * alpha * alpha * alpha) : MathD.TwoPi * System.Math.Sqrt(r * r * r / mu);
            return System.Math.Min(scale, vehicle) / _settings.ScanStepsPerOrbit;
        }

        ClosestApproach Refine(ref Scan scan, double a, double b, double tolerance)
        {
            for (int i = 0; i < MaxBisections && b - a > tolerance; i++)
            {
                double mid = 0.5 * (a + b);
                if (Rate(scan.At(mid)) < 0)
                {
                    a = mid;
                }
                else
                {
                    b = mid;
                }
            }

            return scan.At(0.5 * (a + b));
        }

        static double Rate(in ClosestApproach approach)
        {
            StateVector relative = approach.Relative;
            double range = relative.Position.Magnitude;
            return range > 0 ? Vector3d.Dot(relative.Position, relative.Velocity) / range : 0.0;
        }

        /// <summary>Samples of the arc, re-based on chunk boundaries (well-conditioned Kepler solves over long arcs).</summary>
        struct Scan
        {
            readonly ClosestApproachSearch _owner;
            readonly BodyId _body;
            readonly BodyId _target;
            readonly double _mu;
            readonly double _time;
            readonly StateVector _start;
            readonly double _chunk;
            StateVector _base;
            double _baseDt;

            public Scan(ClosestApproachSearch owner, BodyId body, BodyId target, StateVector start, double mu, double time, double chunk)
            {
                _chunk = chunk;
                _owner = owner;
                _body = body;
                _target = target;
                _mu = mu;
                _time = time;
                _start = start;
                _base = start;
                _baseDt = 0.0;
            }

            public ClosestApproach At(double dt)
            {
                double chunkStart = System.Math.Floor(dt / _chunk) * _chunk;
                if (chunkStart != _baseDt)
                {
                    _base = _owner._orbitMath.Propagate(_start, _mu, chunkStart);
                    _baseDt = chunkStart;
                }

                StateVector vehicle = _owner._orbitMath.Propagate(_base, _mu, dt - _baseDt);
                StateVector target = _owner._ephemeris.StateRelativeTo(_target, _body, _time + dt);
                return new ClosestApproach(_time + dt, (vehicle.Position - target.Position).Magnitude, vehicle, target);
            }
        }
    }
}
