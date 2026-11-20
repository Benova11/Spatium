using System.Collections.Generic;
using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Orbits;

namespace Spatium.Core.Gravity
{
    /// <summary>
    /// Patched conics: only the reference body pulls (a point mass), coasting is Kepler, and the reference
    /// changes when the trajectory leaves the body's sphere of influence (to the parent) or enters a child's.
    /// <para>
    /// SOI exit is analytic (<see cref="IOrbitMath.TryGetTimeToRadius"/>); a state already outside its body's sphere
    /// (beyond a hair of tolerance, or on it and climbing) is re-expressed at once. SOI entry is found by a coarse scan
    /// of distance-to-child minus the child's SOI radius along both conics, with steps of 1/180 of the shorter
    /// of the vehicle's and the child's orbital time scales — never stretched: a long horizon is scanned in chunks of
    /// <see cref="ChunkSamples"/> steps, each propagated from its own start (short, well-conditioned Kepler solves), up to
    /// <see cref="MaxScanSamples"/> samples per call (beyond that the horizon is not searched; callers' horizons — a rails
    /// jump, a map prediction — stay far inside it). A sign change is refined by bisection, and a
    /// local minimum between samples (detected by the range rate changing sign) is located and tested, so a
    /// grazing encounter is not stepped over. The new state is re-expressed with the ephemeris at the
    /// crossing instant, so position and velocity are continuous in the common inertial sense.
    /// </para>
    /// </summary>
    public sealed class PatchedConicsGravityModel : IGravityModel
    {
        const double StepsPerOrbit = 180.0;
        const int ChunkSamples = 10_000;
        const int MaxScanSamples = 2_000_000;

        /// <summary>Beyond this fraction above the SOI radius a state is outside whichever way it moves.</summary>
        const double OutsideTolerance = 1e-9;
        const double TimeTolerance = 1e-6;
        const int MaxBisections = 200;

        readonly IBodyCatalog _catalog;
        readonly IEphemeris _ephemeris;
        readonly IOrbitMath _orbitMath;

        public PatchedConicsGravityModel(IBodyCatalog catalog, IEphemeris ephemeris, IOrbitMath orbitMath)
        {
            _catalog = catalog;
            _ephemeris = ephemeris;
            _orbitMath = orbitMath;
        }

        public Vector3d AccelerationAt(BodyId referenceBody, Vector3d position, double time)
        {
            double mu = _catalog.Get(referenceBody).GravitationalParameter;
            double r2 = position.SqrMagnitude;
            return position * (-mu / (r2 * System.Math.Sqrt(r2)));
        }

        public StateVector Coast(BodyId referenceBody, StateVector state, double time, double dt) =>
            _orbitMath.Propagate(state, _catalog.Get(referenceBody).GravitationalParameter, dt);

        public bool TryFindReferenceChange(BodyId referenceBody, StateVector state, double time, double horizon, out ReferenceChange change)
        {
            change = default;
            if (!(horizon >= 0))
            {
                return false;
            }

            CelestialBodyDefinition body = _catalog.Get(referenceBody);
            double mu = body.GravitationalParameter;
            double best = double.PositiveInfinity;
            BodyId target = BodyId.None;

            if (!body.IsRoot && TryFindExit(body, state, mu, out double exitDt) && exitDt <= horizon)
            {
                best = exitDt;
                target = body.Parent;
            }

            IReadOnlyList<BodyId> children = _catalog.ChildrenOf(referenceBody);
            for (int i = 0; i < children.Count; i++)
            {
                double limit = System.Math.Min(horizon, best);
                if (TryFindEntry(_catalog.Get(children[i]), state, mu, time, limit, out double entryDt) && entryDt < best)
                {
                    best = entryDt;
                    target = children[i];
                }
            }

            if (target.IsNone)
            {
                return false;
            }

            double changeTime = time + best;
            StateVector there = _orbitMath.Propagate(state, mu, best);
            StateVector inNewFrame = target == body.Parent
                ? there + _ephemeris.StateRelativeToParent(referenceBody, changeTime)
                : there - _ephemeris.StateRelativeToParent(target, changeTime);
            change = new ReferenceChange(changeTime, target, inNewFrame);
            return true;
        }

        bool TryFindExit(CelestialBodyDefinition body, StateVector state, double mu, out double dt)
        {
            double soi = body.SphereOfInfluenceRadius;
            double r = state.Position.Magnitude;
            if (r > soi * (1.0 + OutsideTolerance) || (r >= soi && Vector3d.Dot(state.Position, state.Velocity) > 0))
            {
                dt = 0.0;
                return true;
            }

            return _orbitMath.TryGetTimeToRadius(state, mu, soi, RadialDirection.Outward, out dt);
        }

        bool TryFindEntry(CelestialBodyDefinition child, StateVector state, double mu, double time, double limit, out double dt)
        {
            dt = double.PositiveInfinity;
            if (!(limit >= 0))
            {
                return false;
            }

            double soi = child.SphereOfInfluenceRadius;
            StateVector chunkState = state;
            double chunkStart = 0.0;
            Sample(child.Id, chunkState, chunkStart, mu, time, 0.0, soi, out double prevDistance, out double prevRate);
            if (prevDistance < 0 && prevRate < 0)
            {
                dt = 0.0;
                return true;
            }

            double step = ScanStep(child, state, mu);
            double prevDt = 0.0;
            int samples = 0;
            while (prevDt < limit && samples < MaxScanSamples)
            {
                if (samples > 0 && samples % ChunkSamples == 0)
                {
                    // A new chunk: propagate from here so each Kepler solve spans at most one chunk.
                    chunkState = _orbitMath.Propagate(chunkState, mu, prevDt - chunkStart);
                    chunkStart = prevDt;
                }

                double nextDt = System.Math.Min(prevDt + step, limit);
                Sample(child.Id, chunkState, chunkStart, mu, time, nextDt, soi, out double distance, out double rate);
                samples++;

                if (prevDistance > 0 && distance <= 0)
                {
                    dt = RefineCrossing(child.Id, chunkState, chunkStart, mu, time, soi, prevDt, nextDt);
                    return true;
                }

                if (prevDistance > 0 && prevRate < 0 && rate > 0)
                {
                    // A closest approach lies between the samples: does it dip inside the sphere?
                    double closest = RefineClosestApproach(child.Id, chunkState, chunkStart, mu, time, soi, prevDt, nextDt);
                    Sample(child.Id, chunkState, chunkStart, mu, time, closest, soi, out double minDistance, out _);
                    if (minDistance <= 0)
                    {
                        dt = RefineCrossing(child.Id, chunkState, chunkStart, mu, time, soi, prevDt, closest);
                        return true;
                    }
                }

                prevDt = nextDt;
                prevDistance = distance;
                prevRate = rate;
            }

            return false;
        }

        /// <summary>1/180 of the shorter of the child's period and the vehicle's orbital time scale 2π√(|a|³/μ).</summary>
        double ScanStep(CelestialBodyDefinition child, StateVector state, double mu)
        {
            double childA = child.Orbit.SemiMajorAxis;
            double childPeriod = MathD.TwoPi * System.Math.Sqrt(childA * childA * childA / (mu + child.GravitationalParameter));

            double r = state.Position.Magnitude;
            double alpha = System.Math.Abs(2.0 / r - state.Velocity.SqrMagnitude / mu);
            double vehicleScale = alpha * r > 1e-6
                ? MathD.TwoPi / System.Math.Sqrt(mu * alpha * alpha * alpha)
                : MathD.TwoPi * System.Math.Sqrt(r * r * r / mu);

            return System.Math.Min(childPeriod, vehicleScale) / StepsPerOrbit;
        }

        /// <summary>
        /// Distance to the child minus its SOI radius, and its rate, <paramref name="dt"/> after <paramref name="time"/>; the
        /// vehicle is propagated from <paramref name="base"/>, its state at <paramref name="baseDt"/>.
        /// </summary>
        void Sample(BodyId child, StateVector @base, double baseDt, double mu, double time, double dt, double soi, out double distance, out double rate)
        {
            StateVector vehicle = _orbitMath.Propagate(@base, mu, dt - baseDt);
            StateVector relative = vehicle - _ephemeris.StateRelativeToParent(child, time + dt);
            double range = relative.Position.Magnitude;
            distance = range - soi;
            rate = Vector3d.Dot(relative.Position, relative.Velocity) / range;
        }

        /// <summary>Bisection for the SOI crossing in [a, b] (outside at a, inside at b); returns a time at or just inside.</summary>
        double RefineCrossing(BodyId child, StateVector @base, double baseDt, double mu, double time, double soi, double a, double b)
        {
            for (int i = 0; i < MaxBisections && b - a > TimeTolerance; i++)
            {
                double mid = 0.5 * (a + b);
                Sample(child, @base, baseDt, mu, time, mid, soi, out double distance, out _);
                if (distance > 0)
                {
                    a = mid;
                }
                else
                {
                    b = mid;
                }
            }

            return b;
        }

        /// <summary>Bisection on the range rate for the closest approach in [a, b] (closing at a, opening at b).</summary>
        double RefineClosestApproach(BodyId child, StateVector @base, double baseDt, double mu, double time, double soi, double a, double b)
        {
            for (int i = 0; i < MaxBisections && b - a > TimeTolerance; i++)
            {
                double mid = 0.5 * (a + b);
                Sample(child, @base, baseDt, mu, time, mid, soi, out _, out double rate);
                if (rate < 0)
                {
                    a = mid;
                }
                else
                {
                    b = mid;
                }
            }

            return 0.5 * (a + b);
        }
    }
}
