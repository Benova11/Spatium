namespace Spatium.Core.Orbits
{
    /// <summary>The Stumpff functions C(z) and S(z) of universal-variable Kepler propagation, stable near z = 0.</summary>
    internal static class StumpffFunctions
    {
        const double SeriesLimit = 1.0;
        const int SeriesTerms = 12;

        /// <summary>C(z) = (1 − cos √z)/z, continued through 0 and to negative z.</summary>
        public static double C(double z)
        {
            if (z > SeriesLimit)
            {
                double s = System.Math.Sin(0.5 * System.Math.Sqrt(z));
                return 2.0 * s * s / z;
            }

            if (z < -SeriesLimit)
            {
                double s = System.Math.Sinh(0.5 * System.Math.Sqrt(-z));
                return 2.0 * s * s / -z;
            }

            // Σ (−z)^k / (2k+2)!
            double term = 0.5;
            double sum = term;
            for (int k = 1; k < SeriesTerms; k++)
            {
                term *= -z / ((2 * k + 1) * (2 * k + 2));
                sum += term;
            }

            return sum;
        }

        /// <summary>S(z) = (√z − sin √z)/√z³, continued through 0 and to negative z.</summary>
        public static double S(double z)
        {
            if (z > SeriesLimit)
            {
                double sz = System.Math.Sqrt(z);
                return (sz - System.Math.Sin(sz)) / (sz * sz * sz);
            }

            if (z < -SeriesLimit)
            {
                double sz = System.Math.Sqrt(-z);
                return (System.Math.Sinh(sz) - sz) / (sz * sz * sz);
            }

            // Σ (−z)^k / (2k+3)!
            double term = 1.0 / 6.0;
            double sum = term;
            for (int k = 1; k < SeriesTerms; k++)
            {
                term *= -z / ((2 * k + 2) * (2 * k + 3));
                sum += term;
            }

            return sum;
        }
    }
}
