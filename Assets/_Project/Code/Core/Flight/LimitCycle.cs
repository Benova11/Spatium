using Spatium.Core.Math;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// The attitude-propellant closed forms (M6 brief §5). A settled dead-band hold limit-cycles at ω_lc = n·F·ℓ·t_min/(2I), firing every
    /// time it crosses the band, ω_lc/(2θ_db) times a second, n·F·t_min/(I_sp,p·g₀) each: ṁ = (n·F·t_min)²·ℓ/(4·I·θ_db·I_sp,p·g₀) per axis
    /// (no disturbance torques: no gravity gradient or solar pressure). A bang-coast-bang slew to ω: m = 2·I·ω/(ℓ·I_sp·g₀).
    /// </summary>
    public static class LimitCycle
    {
        /// <summary>Propellant rate of a settled hold about one axis, kg/s.</summary>
        public static double MassRate(int nozzles, double thrust, double minimumPulse, double arm, double inertia, double deadBand, double pulsedIsp)
        {
            if (!(inertia > 0) || !(deadBand > 0) || !(pulsedIsp > 0))
            {
                return 0;
            }

            double impulse = nozzles * thrust * minimumPulse;
            return impulse * impulse * arm / (4 * inertia * deadBand * pulsedIsp * PhysicalConstants.StandardGravity);
        }

        /// <summary>Propellant of a bang-coast-bang slew reaching <paramref name="rate"/> rad/s, kg.</summary>
        public static double SlewPropellant(double inertia, double rate, double arm, double isp) =>
            arm > 0 && isp > 0 ? 2 * inertia * System.Math.Abs(rate) / (arm * isp * PhysicalConstants.StandardGravity) : 0;
    }
}
