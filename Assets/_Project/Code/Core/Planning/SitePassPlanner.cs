using System.Collections.Generic;
using Spatium.Core.Bodies;
using Spatium.Core.Flight;
using Spatium.Core.Math;
using Spatium.Core.Orbits;

namespace Spatium.Core.Planning
{
    /// <summary>
    /// The reference <see cref="ISitePassPlanner"/> (S5 T8: one home, review T8 note): passes by a ternary search on the angle between the
    /// vehicle (two-body, about the site's body) and the site, sampled every 15 s; the deorbit <see cref="OutboundPlanningSettings.DeorbitLead"/>
    /// of orbit angle before the pass, its prograde Δv by a secant on the post-burn conic's periapsis; the Sun's crossing by a 10-minute scan
    /// and bisection, kept only with the Sun behind the approach (S6 T11). The Sun's place against the approach: the ground track's heading
    /// atan2(v·east, v·north) of the surface-relative velocity v − ω × r in the site's east-north-up frame, against the Sun's azimuth there.
    /// </summary>
    public sealed class SitePassPlanner : ISitePassPlanner
    {
        const double Day = 86400.0, PassStep = 15.0, SunStep = 600.0;

        readonly IOrbitMath _orbitMath;
        readonly IBodyFrames _frames;
        readonly ILandingSiteReadouts _sites;
        readonly IBodyCatalog _bodies;
        readonly OutboundPlanningSettings _settings;

        public SitePassPlanner(IOrbitMath orbitMath, IBodyFrames frames, ILandingSiteReadouts sites, IBodyCatalog bodies, OutboundPlanningSettings settings)
        {
            _orbitMath = orbitMath;
            _frames = frames;
            _sites = sites;
            _bodies = bodies;
            _settings = settings;
        }

        public List<SitePass> Passes(in SurfaceSite site, StateVector state, double time, double span)
        {
            var passes = new List<SitePass>();
            SurfaceSite at = site;
            double mu = _bodies.Get(site.Body).GravitationalParameter;
            double Angle(double t) => Vector3d.Angle(_orbitMath.Propagate(state, mu, t - time).Position, Direction(at, t));
            double a0 = Angle(time), a1 = Angle(time + PassStep);
            for (double t = time + 2 * PassStep; t <= time + span; t += PassStep)
            {
                double a2 = Angle(t);
                if (a1 <= a0 && a1 < a2)
                {
                    double lo = t - 2 * PassStep, hi = t;
                    for (int i = 0; i < 60; i++)
                    {
                        double m1 = lo + (hi - lo) / 3, m2 = hi - (hi - lo) / 3;
                        if (Angle(m1) < Angle(m2)) hi = m2; else lo = m1;
                    }

                    double when = 0.5 * (lo + hi);
                    StateVector there = _orbitMath.Propagate(state, mu, when - time);
                    Vector3d normal = Vector3d.Cross(there.Position, there.Velocity).Normalized;
                    passes.Add(new SitePass(when, Crossrange(site, normal, when), _sites.SunElevation(site.Body, site.Latitude, site.Longitude, when),
                        SunOffTail(site, there.Velocity, when)));
                }

                a0 = a1;
                a1 = a2;
            }

            return passes;
        }

        public double Deorbit(BodyId body, StateVector state, double time, double passTime, out double deorbitTime)
        {
            CelestialBodyDefinition definition = _bodies.Get(body);
            double mu = definition.GravitationalParameter, r = state.Position.Magnitude;
            double a = 1.0 / (2.0 / r - state.Velocity.SqrMagnitude / mu);
            double period = MathD.TwoPi * System.Math.Sqrt(a * a * a / mu);
            deorbitTime = passTime - _settings.DeorbitLead / MathD.TwoPi * period;
            StateVector there = _orbitMath.Propagate(state, mu, deorbitTime - time);
            double target = definition.Radius + _settings.DescentPeriapsis;
            double Miss(double dv) => PeriapsisRadius(new StateVector(there.Position, there.Velocity + there.Velocity.Normalized * dv), mu) - target;
            double x0 = 0.0, x1 = -20.0, f0 = Miss(x0), f1 = Miss(x1);
            for (int i = 0; i < 30 && System.Math.Abs(f1) > 0.01; i++)
            {
                double x2 = x1 - f1 * (x1 - x0) / (f1 - f0);
                x0 = x1;
                f0 = f1;
                x1 = x2;
                f1 = Miss(x1);
            }

            return x1;
        }

        public double Crossrange(in SurfaceSite site, Vector3d normal, double time) =>
            _bodies.Get(site.Body).Radius * System.Math.Asin(MathD.Clamp(Vector3d.Dot(normal, Direction(site, time)), -1.0, 1.0));

        public double SunCrossing(in SurfaceSite site, double from, double elevation, Vector3d approachNormal)
        {
            SurfaceSite at = site;
            Vector3d normal = approachNormal.Normalized;
            CelestialBodyDefinition body = _bodies.Get(site.Body);
            double speed = System.Math.Sqrt(body.GravitationalParameter / body.Radius);
            double Height(double t) => _sites.SunElevation(at.Body, at.Latitude, at.Longitude, t) - elevation;
            double a = from, fa = Height(a);
            for (double b = from + SunStep; b < from + 31 * Day; b += SunStep)
            {
                double fb = Height(b);
                if (fa < 0 != fb < 0)
                {
                    double lo = a, hi = b;
                    bool rising = fa < 0;
                    for (int i = 0; i < 40; i++)
                    {
                        double m = 0.5 * (lo + hi);
                        if (Height(m) < 0 == rising) lo = m; else hi = m;
                    }

                    // The approach along the plane through the site: the vehicle moves along n × r̂ there, at the circular speed.
                    Vector3d track = Vector3d.Cross(normal, Direction(site, hi)) * speed;
                    if (SunOffTail(site, track, hi) <= _settings.SunBehindCone)
                    {
                        return hi;
                    }
                }

                a = b;
                fa = fb;
            }

            return double.NaN;
        }

        public double SunOffTail(in SurfaceSite site, Vector3d velocity, double time)
        {
            Vector3d where = _frames.SurfacePosition(site.Body, site.Coordinate, time);
            Vector3d ground = velocity - _frames.RotationVelocityAt(site.Body, where);
            Vector3d local = _frames.LocalFrameToInertial(site.Body, site.Coordinate, time).Inverse.Rotate(ground);
            double heading = System.Math.Atan2(local.X, local.Y);
            double sun = _sites.SunAzimuth(site.Body, site.Latitude, site.Longitude, time);
            return System.Math.Abs(MathD.WrapPi(sun - heading - System.Math.PI));
        }

        /// <summary>The site's direction from its body's centre (inertial) at <paramref name="time"/>.</summary>
        Vector3d Direction(in SurfaceSite site, double time) => _frames.SurfacePosition(site.Body, site.Coordinate, time).Normalized;

        /// <summary>The periapsis radius of the conic through <paramref name="state"/>, m.</summary>
        static double PeriapsisRadius(StateVector state, double mu)
        {
            double r = state.Position.Magnitude;
            double a = 1.0 / (2.0 / r - state.Velocity.SqrMagnitude / mu);
            double h = Vector3d.Cross(state.Position, state.Velocity).Magnitude;
            double e = System.Math.Sqrt(System.Math.Max(0, 1 - h * h / (mu * a)));
            return a * (1 - e);
        }
    }
}
