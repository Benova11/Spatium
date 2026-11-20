using Spatium.Core.Math;

namespace Spatium.Core.Orbits
{
    /// <summary>
    /// Two-body (Kepler) orbit mathematics about a point mass of gravitational parameter μ (m³/s²).
    /// Pure and stateless; every state is body-centred inertial, every time is seconds since J2000.
    /// </summary>
    public interface IOrbitMath
    {
        /// <summary>The elements of <paramref name="state"/> at <paramref name="time"/> (which becomes their epoch).</summary>
        OrbitalElements ElementsFromState(StateVector state, double mu, double time);

        /// <summary>The state on the orbit described by <paramref name="elements"/> at <paramref name="time"/>.</summary>
        StateVector StateFromElements(OrbitalElements elements, double mu, double time);

        /// <summary>
        /// The state <paramref name="dt"/> seconds later (earlier when negative) on the conic through
        /// <paramref name="state"/>, by universal variables: ellipse, parabola and hyperbola alike. Ellipses are
        /// reduced modulo the period first, so many revolutions cost no precision.
        /// </summary>
        StateVector Propagate(StateVector state, double mu, double dt);

        /// <summary>Specific orbital energy v²/2 − μ/r, J/kg (negative when bound).</summary>
        double SpecificEnergy(StateVector state, double mu);

        /// <summary>Periapsis radius a(1 − e), m.</summary>
        double PeriapsisRadius(OrbitalElements elements);

        /// <summary>Apoapsis radius a(1 + e), m; +∞ for an open orbit.</summary>
        double ApoapsisRadius(OrbitalElements elements);

        /// <summary>The orbital period 2π√(a³/μ), s; +∞ for an open orbit.</summary>
        double Period(OrbitalElements elements, double mu);

        /// <summary>The mean motion √(μ/|a|³), rad/s.</summary>
        double MeanMotion(OrbitalElements elements, double mu);

        /// <summary>The mean anomaly at <paramref name="time"/> (wrapped into [-π, π) for an ellipse).</summary>
        double MeanAnomalyAt(OrbitalElements elements, double mu, double time);

        /// <summary>The true anomaly at <paramref name="time"/>, in [-π, π).</summary>
        double TrueAnomalyAt(OrbitalElements elements, double mu, double time);

        /// <summary>The true anomaly of <paramref name="state"/>, in [-π, π) (argument of latitude for a circular orbit).</summary>
        double TrueAnomalyOf(StateVector state, double mu);

        /// <summary>Solves Kepler's equation: the eccentric anomaly E (ellipse) or hyperbolic anomaly F (hyperbola) for a mean anomaly.</summary>
        double EccentricAnomalyFromMean(double meanAnomaly, double eccentricity);

        /// <summary>The mean anomaly for an eccentric (E) or hyperbolic (F) anomaly.</summary>
        double MeanAnomalyFromEccentric(double eccentricAnomaly, double eccentricity);

        /// <summary>The eccentric (E) or hyperbolic (F) anomaly for a true anomaly.</summary>
        double EccentricAnomalyFromTrue(double trueAnomaly, double eccentricity);

        /// <summary>The true anomaly, in [-π, π), for an eccentric (E) or hyperbolic (F) anomaly.</summary>
        double TrueAnomalyFromEccentric(double eccentricAnomaly, double eccentricity);

        /// <summary>The true anomaly, in [-π, π), for a mean anomaly.</summary>
        double TrueAnomalyFromMean(double meanAnomaly, double eccentricity);

        /// <summary>The mean anomaly for a true anomaly.</summary>
        double MeanAnomalyFromTrue(double trueAnomaly, double eccentricity);

        /// <summary>Seconds until the next periapsis, in [0, period); +∞ on an open orbit already past periapsis or a circular orbit.</summary>
        double TimeToPeriapsis(StateVector state, double mu);

        /// <summary>Seconds until the next apoapsis, in [0, period); +∞ on an open or circular orbit.</summary>
        double TimeToApoapsis(StateVector state, double mu);

        /// <summary>
        /// Seconds until the orbit next crosses <paramref name="radius"/> in <paramref name="direction"/>
        /// (≥ 0). False when it never does: the radius is outside [periapsis, apoapsis], the orbit is circular,
        /// or (open orbit) the crossing is already behind.
        /// </summary>
        bool TryGetTimeToRadius(StateVector state, double mu, double radius, RadialDirection direction, out double dt);

        /// <summary>The body-centred position on the orbit at a true anomaly — for drawing.</summary>
        Vector3d PositionAtTrueAnomaly(OrbitalElements elements, double trueAnomaly);
    }
}
