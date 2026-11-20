namespace Spatium.Core.Terrain
{
    /// <summary>
    /// The uniform Catmull-Rom cubic (Keys' cubic convolution with a = −½; Keys, <i>IEEE Trans. ASSP</i> 29(6), 1981): C¹, it
    /// interpolates the samples and reproduces polynomials up to degree 2 exactly. For the fraction t ∈ [0, 1) between samples
    /// p₁ and p₂ of p₀…p₃ the weights are w₀ = (−t³ + 2t² − t)/2, w₁ = (3t³ − 5t² + 2)/2, w₂ = (−3t³ + 4t² + t)/2,
    /// w₃ = (t³ − t²)/2, and their t-derivatives.
    /// <para>Overshoot bound (for upper bounds of the interpolant): the negative weights sum to at most t(1 − t)/2 ≤ ⅛ in 1-D,
    /// so in 2-D the negative products sum to at most 2·(9/8)·(1/8) = 9/32, and over a 4 × 4 stencil with maximum M and minimum m
    /// the interpolant is at most M + (9/32)(M − m) (<see cref="OvershootFactor"/>).</para>
    /// </summary>
    public static class CatmullRom
    {
        /// <summary>9/32: the 2-D overshoot factor of the bicubic interpolant over its 4 × 4 stencil's range.</summary>
        public const double OvershootFactor = 9.0 / 32.0;

        public static void Weights(double t, out double w0, out double w1, out double w2, out double w3)
        {
            double t2 = t * t, t3 = t2 * t;
            w0 = 0.5 * (-t3 + 2.0 * t2 - t);
            w1 = 0.5 * (3.0 * t3 - 5.0 * t2 + 2.0);
            w2 = 0.5 * (-3.0 * t3 + 4.0 * t2 + t);
            w3 = 0.5 * (t3 - t2);
        }

        public static void Derivatives(double t, out double d0, out double d1, out double d2, out double d3)
        {
            double t2 = t * t;
            d0 = 0.5 * (-3.0 * t2 + 4.0 * t - 1.0);
            d1 = 0.5 * (9.0 * t2 - 10.0 * t);
            d2 = 0.5 * (-9.0 * t2 + 8.0 * t + 1.0);
            d3 = 0.5 * (3.0 * t2 - 2.0 * t);
        }
    }
}
