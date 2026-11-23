using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Orbits;

namespace Spatium.Core.Planning
{
    /// <summary>
    /// The reference <see cref="ITargetReadoutCalculator"/>. Relative nodes: the ascending node lies along ĥ_t × ĥ_v (the node
    /// vector of the vehicle's plane against the target's, Vallado §2.5); the time to it is the mean-anomaly difference to its
    /// true anomaly over the mean motion (the next passage on an ellipse; only ahead of the vehicle and inside the asymptotes on
    /// a hyperbola).
    /// </summary>
    public sealed class TargetReadoutCalculator : ITargetReadoutCalculator
    {
        const double Coplanar = 1e-12;

        readonly IBodyCatalog _catalog;
        readonly IEphemeris _ephemeris;
        readonly IOrbitMath _orbitMath;

        public TargetReadoutCalculator(IBodyCatalog catalog, IEphemeris ephemeris, IOrbitMath orbitMath)
        {
            _catalog = catalog;
            _ephemeris = ephemeris;
            _orbitMath = orbitMath;
        }

        public TargetReadout Compute(BodyId referenceBody, StateVector state, double time, PlanTarget target)
        {
            if (target.Kind != TargetKind.Body || !_catalog.Contains(target.Body) || !_catalog.Contains(referenceBody))
            {
                return new TargetReadout(TargetKind.None, BodyId.None, false, double.NaN, double.NaN, false, double.NaN, double.NaN, double.NaN, double.NaN, double.NaN);
            }

            BodyId body = target.Body;
            if (body == referenceBody)
            {
                return new TargetReadout(TargetKind.Body, body, true, state.Position.Magnitude, double.NaN, false, double.NaN, double.NaN, double.NaN, double.NaN, double.NaN);
            }

            StateVector other = _ephemeris.StateRelativeTo(body, referenceBody, time);
            double distance = (state.Position - other.Position).Magnitude;
            if (_catalog.Get(body).Parent != referenceBody)
            {
                return new TargetReadout(TargetKind.Body, body, false, distance, double.NaN, false, double.NaN, double.NaN, double.NaN, double.NaN, double.NaN);
            }

            Vector3d hv = Vector3d.Cross(state.Position, state.Velocity).Normalized;
            Vector3d ht = Vector3d.Cross(other.Position, other.Velocity).Normalized;
            double relative = System.Math.Acos(MathD.Clamp(Vector3d.Dot(hv, ht), -1, 1));

            Vector3d inPlane = Vector3d.ProjectOnPlane(other.Position, hv);
            double phase = MathD.WrapTwoPi(AngleAbout(state.Position, inPlane, hv));

            double mu = _catalog.Get(referenceBody).GravitationalParameter;
            Vector3d line = Vector3d.Cross(ht, hv);
            double toAn = double.NaN, toDn = double.NaN, dvAn = double.NaN, dvDn = double.NaN;
            // Relative nodes only on a path that stays above the body (UX gate leftover, S6 T6): on the pad, or on a conic through the ground,
            // a node passage and its plane change are not flyable (the pad read `REL AN dv 163 962 m/s`) — none, shown as dashes.
            if (line.Magnitude > Coplanar && ClearsBody(state, mu, _catalog.Get(referenceBody).Radius))
            {
                Vector3d ascending = line.Normalized;
                toAn = TimeToDirection(state, mu, ascending, hv);
                toDn = TimeToDirection(state, mu, -ascending, hv);
                dvAn = PlaneChange(state, mu, toAn, relative);
                dvDn = PlaneChange(state, mu, toDn, relative);
            }

            return new TargetReadout(TargetKind.Body, body, false, distance, relative, true, phase, toAn, toDn, dvAn, dvDn);
        }

        /// <summary>The conic's periapsis r_p = a(1 − e) lies above the body's radius (ellipse or hyperbola alike: a &lt; 0 with e &gt; 1).</summary>
        bool ClearsBody(StateVector state, double mu, double radius)
        {
            OrbitalElements elements = _orbitMath.ElementsFromState(state, mu, 0.0);
            return elements.SemiMajorAxis * (1.0 - elements.Eccentricity) > radius;
        }

        /// <summary>Time until the vehicle's position points along <paramref name="direction"/> (in its plane); NaN if never.</summary>
        double TimeToDirection(StateVector state, double mu, Vector3d direction, Vector3d normal)
        {
            double sweep = MathD.WrapTwoPi(AngleAbout(state.Position, direction, normal));
            double e = _orbitMath.ElementsFromState(state, mu, 0.0).Eccentricity;
            double nowAnomaly = _orbitMath.TrueAnomalyOf(state, mu);
            double thenAnomaly = nowAnomaly + sweep;
            if (e >= 1.0)
            {
                double limit = System.Math.Acos(-1.0 / e);
                if (thenAnomaly >= limit)
                {
                    return double.NaN;
                }
            }

            double meanNow = _orbitMath.MeanAnomalyFromTrue(nowAnomaly, e);
            double meanThen = _orbitMath.MeanAnomalyFromTrue(MathD.WrapPi(thenAnomaly), e);
            double n = _orbitMath.MeanMotion(_orbitMath.ElementsFromState(state, mu, 0.0), mu);
            double delta = meanThen - meanNow;
            if (e < 1.0)
            {
                delta = MathD.WrapTwoPi(delta);
            }

            return delta >= 0 ? delta / n : double.NaN;
        }

        /// <summary>2·v_h·sin(Δi/2) at the state <paramref name="dt"/> ahead (rotation of the velocity about the radius).</summary>
        double PlaneChange(StateVector state, double mu, double dt, double inclination)
        {
            if (double.IsNaN(dt))
            {
                return double.NaN;
            }

            StateVector there = _orbitMath.Propagate(state, mu, dt);
            double horizontal = Vector3d.Cross(there.Position, there.Velocity).Magnitude / there.Position.Magnitude;
            return 2.0 * horizontal * System.Math.Sin(0.5 * inclination);
        }

        /// <summary>Signed angle from <paramref name="from"/> to <paramref name="to"/> about <paramref name="axis"/>, rad.</summary>
        static double AngleAbout(Vector3d from, Vector3d to, Vector3d axis) =>
            System.Math.Atan2(Vector3d.Dot(Vector3d.Cross(from, to), axis), Vector3d.Dot(from, to));
    }
}
