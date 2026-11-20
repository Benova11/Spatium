namespace Spatium.Core.Planning
{
    /// <summary>
    /// The closed forms of brief §B (pure functions; the one home for them). Masses kg, thrust N, exhaust velocity m/s
    /// (v_e = I_sp·g₀), Δv m/s, times s.
    /// </summary>
    public static class BurnFormulas
    {
        /// <summary>
        /// Constant-thrust burn time for <paramref name="deltaV"/> from mass m₀ (Tsiolkovsky, solved for the propellant):
        /// t_b = (m₀·v_e/F)·(1 − e^(−Δv/v_e)). Brief §B "Burn time, one stage" (with F = θ·F_max for a throttle θ).
        /// </summary>
        public static double BurnTime(double initialMass, double thrust, double exhaustVelocity, double deltaV) =>
            initialMass * exhaustVelocity / thrust * -ExpM1(-deltaV / exhaustVelocity);

        /// <summary>
        /// Δv delivered after burning for <paramref name="time"/> at constant thrust from mass m₀: v_e·ln(m₀/(m₀ − ṁt)),
        /// ṁ = F/v_e (the inverse of <see cref="BurnTime"/>).
        /// </summary>
        public static double DeltaVAfter(double initialMass, double thrust, double exhaustVelocity, double time) =>
            -exhaustVelocity * System.Math.Log(1.0 - thrust * time / (exhaustVelocity * initialMass));

        /// <summary>
        /// Robbins' finite-burn loss for an inertially fixed burn centred on the node: ΔV_loss ≈ ΔV·(n·t_b)²/24, n the orbital
        /// angular rate at the node (Robbins, <i>AIAA J.</i> 4(8), 1966; brief §B).
        /// </summary>
        public static double RobbinsLoss(double deltaV, double angularRate, double burnTime)
        {
            double x = angularRate * burnTime;
            return deltaV * x * x / 24.0;
        }

        /// <summary>e^x − 1, accurate for small x (so a 0.01 m/s burn's time is not lost to cancellation).</summary>
        static double ExpM1(double x) =>
            System.Math.Abs(x) < 1e-5 ? x + 0.5 * x * x + x * x * x / 6.0 : System.Math.Exp(x) - 1.0;
    }
}
