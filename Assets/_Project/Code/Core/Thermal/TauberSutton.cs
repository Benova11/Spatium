namespace Spatium.Core.Thermal
{
    /// <summary>
    /// The Tauber–Sutton stagnation-point <b>radiative</b> heating correlation for Earth air (M. E. Tauber and K. Sutton, "Stagnation-Point
    /// Radiative Heating Relations for Earth and Mars Entries", J. Spacecraft and Rockets 28(1), 1991, pp. 40–42):
    /// <code>
    /// q̇_rad = C · R_n^a · ρ^b · f(V)            W/cm², R_n in m, ρ in kg/m³
    /// C = 4.736e4,  b = 1.22,  a = 1.072e6 · V^−1.88 · ρ^−0.325   (V in m/s)
    /// a ≤ 1.0 for R_n ≤ 1 m;  a ≤ 0.6 for 1 m &lt; R_n ≤ 2 m;  a ≤ 0.5 for R_n &gt; 2 m (the paper's caps; it lists 2–3 m)
    /// </code>
    /// with f(V) the paper's table for Earth from 9.0 to 16.0 km/s (<see cref="Speeds"/>, <see cref="Values"/>), interpolated linearly. The
    /// paper fits ρ 6.7e-5–6.3e-4 kg/m³ and R_n 0.3–23 m; it is known to over-predict at lunar-return speeds, which is why the game flies
    /// half of it (<see cref="ThermalSettings.RadiativeFactor"/>, S5 T9 / astrodynamics review A4). The speed range the game applies it over
    /// is data (<see cref="ThermalSettings.RadiativeMinSpeed"/>, <see cref="ThermalSettings.RadiativeMaxSpeed"/>). Pure; the full correlation
    /// (factor 1).
    /// </summary>
    public static class TauberSutton
    {
        /// <summary>C, the correlation's constant for Earth air (W/cm² with R_n in m and ρ in kg/m³).</summary>
        public const double Constant = 4.736e4;

        /// <summary>b, the density exponent.</summary>
        public const double DensityExponent = 1.22;

        /// <summary>The table's speeds, m/s (Tauber &amp; Sutton 1991, Earth).</summary>
        static readonly double[] Speeds =
        {
            9000, 9250, 9500, 9750, 10000, 10250, 10500, 10750, 11000, 11500, 12000, 12500, 13000, 13500, 14000, 14500, 15000, 15500, 16000,
        };

        /// <summary>f(V) at <see cref="Speeds"/> (Tauber &amp; Sutton 1991, Earth).</summary>
        static readonly double[] Values =
        {
            1.5, 4.3, 9.7, 19.5, 35, 55, 81, 115, 151, 238, 359, 495, 660, 850, 1065, 1313, 1550, 1780, 2040,
        };

        /// <summary>
        /// The full correlation's stagnation radiative flux, W/m², at density <paramref name="density"/> (kg/m³), nose radius
        /// <paramref name="noseRadius"/> (m) and speed <paramref name="speed"/> (m/s); f(V) held at the table's ends outside it (0 below 9 km/s
        /// is the caller's speed range).
        /// </summary>
        public static double StagnationFlux(double density, double noseRadius, double speed)
        {
            if (!(density > 0) || !(noseRadius > 0) || !(speed > 0))
            {
                return 0;
            }

            double cap = noseRadius <= 1.0 ? 1.0 : noseRadius <= 2.0 ? 0.6 : 0.5;
            double a = System.Math.Min(cap, 1.072e6 * System.Math.Pow(speed, -1.88) * System.Math.Pow(density, -0.325));
            double wattsPerSquareCentimetre = Constant * System.Math.Pow(noseRadius, a) * System.Math.Pow(density, DensityExponent) * F(speed);
            return wattsPerSquareCentimetre * 1e4;
        }

        /// <summary>f(V), linear in the table.</summary>
        public static double F(double speed)
        {
            if (speed <= Speeds[0])
            {
                return Values[0];
            }

            for (int i = 1; i < Speeds.Length; i++)
            {
                if (speed <= Speeds[i])
                {
                    double t = (speed - Speeds[i - 1]) / (Speeds[i] - Speeds[i - 1]);
                    return Values[i - 1] + t * (Values[i] - Values[i - 1]);
                }
            }

            return Values[Values.Length - 1];
        }
    }
}
