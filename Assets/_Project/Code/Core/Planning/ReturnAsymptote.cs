using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Orbits;

namespace Spatium.Core.Planning
{
    /// <summary>
    /// The departure asymptote of a return from a moon to its parent (M5 brief §A "plane rule", §B): the hyperbolic excess velocity
    /// v∞ (inertial axes) the moon must be left with so that the parent-centred conic from the moon's distance reaches the parent's
    /// entry interface at the planning angle after the asked return time. The first guess of the TEI solver and the direction of the
    /// lunar ascent's plane rule.
    /// </summary>
    public interface IReturnAsymptote
    {
        /// <summary>
        /// v∞ for a TEI at <paramref name="departure"/> from <paramref name="body"/> (a moon whose parent has an entry corridor), entering
        /// <paramref name="returnTime"/> later; false when the body has no parent with a corridor.
        /// </summary>
        bool TryGet(BodyId body, double departure, double returnTime, out Vector3d excessVelocity);
    }

    /// <summary>
    /// The reference <see cref="IReturnAsymptote"/>, planar patched conics (brief §B's method): the moon's state about its parent at the
    /// sphere-of-influence exit (TEI + the departure hyperbola's time out to R_SOI from the departure orbit's radius; the exit point the moon's place
    /// plus R_SOI along v∞; iterated six times); the parent-centred ellipse with periapsis r_p and apoapsis r_a found by
    /// two nested bisections — r_a for the flight time from the moon's distance to the interface (TEI → EI less the time to the SOI
    /// exit; monotonic in r_a), r_p for the inertial γ at the interface (monotonic in r_p); prograde, in the moon's orbit plane. Then
    /// v∞ = v_conic(r_moon) − v_moon. Fixed iteration counts (a few thousand closed-form evaluations); deterministic.
    /// </summary>
    public sealed class ReturnAsymptote : IReturnAsymptote
    {
        const int Bisections = 60, SoiPasses = 6;

        readonly IBodyCatalog _bodies;
        readonly IEphemeris _ephemeris;
        readonly ReturnPlanningSettings _settings;

        public ReturnAsymptote(IBodyCatalog bodies, IEphemeris ephemeris, ReturnPlanningSettings settings)
        {
            _bodies = bodies;
            _ephemeris = ephemeris;
            _settings = settings;
        }

        public bool TryGet(BodyId body, double departure, double returnTime, out Vector3d excessVelocity)
        {
            excessVelocity = Vector3d.Zero;
            CelestialBodyDefinition moon = _bodies.Get(body);
            if (moon.Parent == BodyId.None)
            {
                return false;
            }

            CelestialBodyDefinition parent = _bodies.Get(moon.Parent);
            EntryCorridor corridor = parent.Atmosphere.Entry;
            if (!corridor.Exists)
            {
                return false;
            }

            double mu = parent.GravitationalParameter, interfaceRadius = parent.Radius + corridor.InterfaceAltitude;
            double soi = moon.SphereOfInfluenceRadius, departure0 = moon.Radius + _settings.DepartureAltitude;
            double soiTime = soi / 1000.0;
            Vector3d offset = Vector3d.Zero;
            for (int pass = 0; pass < SoiPasses; pass++)
            {
                // The parent-centred conic starts at the sphere-of-influence exit: the moon's place then plus R_SOI along v∞.
                double exit = departure + soiTime;
                StateVector state = _ephemeris.StateRelativeTo(body, moon.Parent, exit);
                Vector3d position = state.Position + offset;
                double r = position.Magnitude;
                double flight = System.Math.Max(returnTime - soiTime, 0.05 * returnTime);
                Conic(mu, r, interfaceRadius, flight, _settings.TargetFlightPathAngle, out double periapsis, out double apoapsis);
                Vector3d radial = position / r;
                Vector3d along = Vector3d.Cross(Vector3d.Cross(state.Position, state.Velocity).Normalized, radial);
                VelocityAt(mu, periapsis, apoapsis, r, out double vr, out double vt);
                excessVelocity = radial * vr + along * vt - state.Velocity;
                double vInfinity = System.Math.Max(excessVelocity.Magnitude, 100.0);
                offset = excessVelocity / vInfinity * soi;
                soiTime = HyperbolicTime(moon.GravitationalParameter, departure0, vInfinity, soi);
            }

            return true;
        }

        /// <summary>Time on the departure hyperbola (periapsis <paramref name="periapsis"/>, excess <paramref name="vInfinity"/>) from periapsis out to <paramref name="r"/>, s.</summary>
        static double HyperbolicTime(double mu, double periapsis, double vInfinity, double r)
        {
            double a = -mu / (vInfinity * vInfinity), e = 1.0 + periapsis * vInfinity * vInfinity / mu;
            double coshF = (1.0 - r / a) / e;
            double f = System.Math.Log(coshF + System.Math.Sqrt(coshF * coshF - 1.0));
            return (e * System.Math.Sinh(f) - f) * System.Math.Sqrt(-a * a * a / mu);
        }

        /// <summary>The ellipse (periapsis, apoapsis radii) that flies from <paramref name="r"/> in to <paramref name="interfaceRadius"/> in <paramref name="flight"/> s, crossing it at <paramref name="gamma"/>.</summary>
        internal static void Conic(double mu, double r, double interfaceRadius, double flight, double gamma, out double periapsis, out double apoapsis)
        {
            double lo = 0.5 * interfaceRadius, hi = interfaceRadius * (1 - 1e-9);
            apoapsis = r;
            for (int i = 0; i < Bisections; i++)
            {
                double rp = 0.5 * (lo + hi);
                double ra = ApoapsisFor(mu, rp, r, interfaceRadius, flight);
                // A higher periapsis is a shallower (less negative) crossing.
                if (FlightPathAngle(mu, rp, ra, interfaceRadius) < gamma) lo = rp; else hi = rp;
                apoapsis = ra;
            }

            periapsis = 0.5 * (lo + hi);
            apoapsis = ApoapsisFor(mu, periapsis, r, interfaceRadius, flight);
        }

        /// <summary>The apoapsis for which the inbound flight from <paramref name="r"/> to <paramref name="interfaceRadius"/> takes <paramref name="flight"/> s (shorter for a larger apoapsis).</summary>
        static double ApoapsisFor(double mu, double rp, double r, double interfaceRadius, double flight)
        {
            double lo = r, hi = 1000.0 * r;
            if (FlightTime(mu, rp, lo, r, interfaceRadius) <= flight)
            {
                return lo;
            }

            for (int i = 0; i < Bisections; i++)
            {
                double ra = System.Math.Sqrt(lo * hi);
                if (FlightTime(mu, rp, ra, r, interfaceRadius) > flight) lo = ra; else hi = ra;
            }

            return System.Math.Sqrt(lo * hi);
        }

        /// <summary>Time on the ellipse (rp, ra) from radius <paramref name="r"/> inbound to <paramref name="inner"/>, s.</summary>
        static double FlightTime(double mu, double rp, double ra, double r, double inner) => FromPeriapsis(mu, rp, ra, r) - FromPeriapsis(mu, rp, ra, inner);

        static double FromPeriapsis(double mu, double rp, double ra, double r)
        {
            double a = 0.5 * (rp + ra), e = (ra - rp) / (ra + rp);
            double cosE = MathD.Clamp((1 - r / a) / e, -1, 1), E = System.Math.Acos(cosE);
            return (E - e * System.Math.Sin(E)) * System.Math.Sqrt(a * a * a / mu);
        }

        /// <summary>The inbound flight-path angle at <paramref name="r"/> on the ellipse (rp, ra), rad (negative).</summary>
        static double FlightPathAngle(double mu, double rp, double ra, double r)
        {
            VelocityAt(mu, rp, ra, r, out double vr, out double vt);
            return System.Math.Atan2(vr, vt);
        }

        /// <summary>The inbound radial (negative) and transverse velocity at <paramref name="r"/> on the ellipse (rp, ra), m/s.</summary>
        static void VelocityAt(double mu, double rp, double ra, double r, out double radial, out double transverse)
        {
            double a = 0.5 * (rp + ra);
            double h = System.Math.Sqrt(2.0 * mu * rp * ra / (rp + ra));
            double v2 = mu * (2.0 / r - 1.0 / a);
            transverse = h / r;
            radial = -System.Math.Sqrt(System.Math.Max(0.0, v2 - transverse * transverse));
        }
    }
}
