namespace Spatium.Core.Flight
{
    /// <summary>
    /// The thrust integrals of powered explicit guidance over a burn of <see cref="Duration"/> T from its start (t = 0), for
    /// a thrust acceleration a(t) (UPFG: Brand, Brown &amp; Higgins, "Space Shuttle GN&amp;C Equation Document No. 24:
    /// Unified Powered Flight Guidance", NASA JSC, 1973, NTRS 19740004402; the per-stage forms as in PEGAS <c>upfg.m</c>):
    /// <list type="bullet">
    /// <item>L = ∫a dt (velocity gained), J = ∫a·t dt, H = ∫a·t² dt;</item>
    /// <item>S = ∫₀ᵀ∫₀ᵗ a(s) ds dt (position gained) = L·T − J, Q = ∫₀ᵀ∫₀ᵗ a(s)·s ds dt = J·T − H, P = ∫₀ᵀ∫₀ᵗ a(s)·s² ds dt.</item>
    /// </list>
    /// A burn is built from segments with <see cref="Then"/>; each segment's own closed form is about its own start. SI.
    /// </summary>
    public readonly struct ThrustIntegrals
    {
        public ThrustIntegrals(double duration, double l, double j, double s, double q, double p, double h)
        {
            Duration = duration;
            L = l;
            J = j;
            S = s;
            Q = q;
            P = p;
            H = h;
        }

        /// <summary>T, s.</summary>
        public double Duration { get; }

        /// <summary>∫a dt, m/s.</summary>
        public double L { get; }

        /// <summary>∫a·t dt, m.</summary>
        public double J { get; }

        /// <summary>∫∫a, m.</summary>
        public double S { get; }

        /// <summary>∫∫a·s, m·s.</summary>
        public double Q { get; }

        /// <summary>∫∫a·s², m·s².</summary>
        public double P { get; }

        /// <summary>∫a·t² dt, m·s.</summary>
        public double H { get; }

        /// <summary>
        /// A constant-thrust segment of <paramref name="burnTime"/> t_b: a(t) = v_e/(τ − t) with τ = m₀/ṁ (the time to burn
        /// the whole mass). L = −v_e ln(1 − t_b/τ); J = τL − v_e t_b; S = t_b L − J; H = τJ − v_e t_b²/2; Q = t_b J − H;
        /// P = Q·τ − v_e t_b³/6 (PEGAS's forms, each checked here by expanding w/(τ − w) = τ/(τ − w) − 1).
        /// </summary>
        public static ThrustIntegrals ConstantThrust(double exhaustVelocity, double tau, double burnTime)
        {
            double tb = burnTime, ve = exhaustVelocity;
            double l = -ve * System.Math.Log(1.0 - tb / tau);
            double j = tau * l - ve * tb;
            double s = tb * l - j;
            double h = tau * j - 0.5 * ve * tb * tb;
            double q = tb * j - h;
            double p = q * tau - ve * tb * tb * tb / 6.0;
            return new ThrustIntegrals(tb, l, j, s, q, p, h);
        }

        /// <summary>
        /// A constant-acceleration segment (the throttle holding the g-limit): L = a t_b, J = S = a t_b²/2, H = a t_b³/3,
        /// Q = a t_b³/6, P = a t_b⁴/12.
        /// </summary>
        public static ThrustIntegrals ConstantAcceleration(double acceleration, double burnTime)
        {
            double a = acceleration, tb = burnTime, tb2 = tb * tb;
            return new ThrustIntegrals(tb, a * tb, 0.5 * a * tb2, 0.5 * a * tb2, a * tb2 * tb / 6.0, a * tb2 * tb2 / 12.0, a * tb2 * tb / 3.0);
        }

        /// <summary>An unpowered gap (staging: separation and spool-up): all integrals 0 over <paramref name="duration"/>.</summary>
        public static ThrustIntegrals Coast(double duration) => new ThrustIntegrals(duration, 0, 0, 0, 0, 0, 0);

        /// <summary>
        /// This burn followed by <paramref name="next"/> (its integrals about its own start), the whole about this burn's
        /// start. With T_A this burn's duration and T_B the next's: L = L_A + L_B; J = J_A + J_B + T_A L_B;
        /// H = H_A + H_B + 2T_A J_B + T_A² L_B; S = S_A + S_B + L_A T_B; Q = Q_A + Q_B + T_A S_B + J_A T_B;
        /// P = P_A + P_B + 2T_A Q_B + T_A² S_B + H_A T_B (shift s → T_A + s inside the next segment's integrals; the
        /// velocity, J and H gained so far carry over its duration). PEGAS accumulates the same sums.
        /// </summary>
        public ThrustIntegrals Then(in ThrustIntegrals next)
        {
            double ta = Duration, tb = next.Duration;
            return new ThrustIntegrals(
                ta + tb,
                L + next.L,
                J + next.J + ta * next.L,
                S + next.S + L * tb,
                Q + next.Q + ta * next.S + J * tb,
                P + next.P + 2.0 * ta * next.Q + ta * ta * next.S + H * tb,
                H + next.H + 2.0 * ta * next.J + ta * ta * next.L);
        }
    }
}
