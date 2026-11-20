namespace Spatium.Core.Aerodynamics
{
    /// <summary>
    /// The one builder of a conical face's pressure-drag table (a conical transition's windward annulus; design §8):
    /// C_d(Mach) on the annulus from the cone half-angle θ.
    /// <list type="bullet">
    /// <item>Supersonic (M ≥ 1.1): Rasmussen's hypersonic-similarity result for a cone (Rasmussen, <i>Hypersonic Flow</i>,
    /// 1994, eq. 5.29), C_p = sin²θ·{1 + [(γ+1)K² + 2]/[(γ−1)K² + 2]·ln[(γ+1)/2 + 1/K²]}, K = M·sin θ, γ = 1.4. It tends
    /// to 2.09·sin²θ — Newtonian (2 sin²θ) within 5 % — at hypersonic Mach and rises toward Mach 1, where the shock
    /// detaches.</item>
    /// <item>Subsonic (M ≤ 0.6): <see cref="SubsonicPressureDrag"/> (a shoulder's forebody pressure drag, Hoerner ch. 3;
    /// never more than the hypersonic value, so a slender cone stays slender).</item>
    /// <item>Between 0.6 and 1.1 the table interpolates linearly: the transonic rise to the peak at 1.1.</item>
    /// </list>
    /// Uncertain to roughly ±20 % against Taylor–Maccoll and wind-tunnel data at low supersonic Mach; good enough for a
    /// launcher adapter's few-percent share of the drag.
    /// </summary>
    public static class ConeWaveDrag
    {
        /// <summary>Subsonic pressure-drag coefficient of a conical shoulder, on the annulus.</summary>
        public const double SubsonicPressureDrag = 0.05;

        /// <summary>Ratio of specific heats of air.</summary>
        const double Gamma = 1.4;

        static readonly double[] Mach = { 0.0, 0.6, 1.1, 1.3, 1.5, 2.0, 3.0, 5.0, 10.0 };

        /// <summary>The C_d(Mach) table of a cone of half-angle <paramref name="halfAngle"/>, rad (0 &lt; θ &lt; π/2).</summary>
        public static MachTable Table(double halfAngle)
        {
            double sin = System.Math.Sin(halfAngle);
            var values = new double[Mach.Length];
            double subsonic = System.Math.Min(SubsonicPressureDrag, Supersonic(sin, Mach[Mach.Length - 1]));
            for (int i = 0; i < Mach.Length; i++)
            {
                values[i] = Mach[i] < 1.0 ? subsonic : Supersonic(sin, Mach[i]);
            }

            return new MachTable(Mach, values);
        }

        /// <summary>The supersonic cone pressure coefficient at <paramref name="mach"/> (hypersonic similarity), sin θ = <paramref name="sin"/>.</summary>
        public static double Supersonic(double sin, double mach)
        {
            double k2 = mach * sin * mach * sin;
            if (!(k2 > 0))
            {
                return 0;
            }

            double bracket = ((Gamma + 1) * k2 + 2) / ((Gamma - 1) * k2 + 2) * System.Math.Log((Gamma + 1) / 2 + 1 / k2);
            return sin * sin * (1 + bracket);
        }
    }
}
