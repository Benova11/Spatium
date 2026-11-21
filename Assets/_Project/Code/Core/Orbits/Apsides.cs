using Spatium.Core.Math;

namespace Spatium.Core.Orbits
{
    /// <summary>The two-body periapsis of a state (pure; the programs' engage checks and guards).</summary>
    public static class Apsides
    {
        /// <summary>
        /// The periapsis radius of <paramref name="state"/> about a body of <paramref name="mu"/>, m: a(1 − e) on an ellipse,
        /// p/(1 + e) on an open orbit (h²/μ = p).
        /// </summary>
        public static double PeriapsisRadius(StateVector state, double mu)
        {
            double r = state.Position.Magnitude;
            double a = 1.0 / (2.0 / r - state.Velocity.SqrMagnitude / mu);
            double h = Vector3d.Cross(state.Position, state.Velocity).Magnitude;
            double p = h * h / mu;
            double e = System.Math.Sqrt(System.Math.Max(0.0, 1.0 - p / a));
            return a > 0 ? a * (1 - e) : p / (1 + e);
        }
    }
}
