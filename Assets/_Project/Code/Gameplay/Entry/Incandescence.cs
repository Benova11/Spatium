using UnityEngine;

namespace Spatium.Gameplay.Entry
{
    /// <summary>
    /// The light a hot surface gives off (pure, engine-light): Planck's law integrated against the CIE 1931 colour-matching functions
    /// (Wyman, Sloan &amp; Shirley 2013's multi-lobe fit) into linear sRGB (Rec. 709) radiance in nits — luminance-correct colour
    /// at every temperature, so a part at 900 K is a dull red and the heat shield at 2,800 K a yellow-white, and the brightness follows
    /// T⁴ and the eye's response together. A table from 500 K to 4,000 K, built once, interpolated per call; allocation-free.
    /// </summary>
    public sealed class Incandescence
    {
        const float MinTemperature = 500f, MaxTemperature = 4000f;
        const int Steps = 141;
        readonly Color[] _table = new Color[Steps];

        public Incandescence()
        {
            const double h = 6.62607015e-34, c = 2.99792458e8, k = 1.380649e-23;
            for (int i = 0; i < Steps; i++)
            {
                double t = MinTemperature + (MaxTemperature - MinTemperature) * i / (Steps - 1);
                double x = 0, y = 0, z = 0;
                for (int nm = 380; nm <= 780; nm += 5)
                {
                    double lambda = nm * 1e-9;
                    // Spectral radiance, W/(m²·sr·m), times the 5 nm step.
                    double radiance = 2.0 * h * c * c / System.Math.Pow(lambda, 5) / (System.Math.Exp(h * c / (lambda * k * t)) - 1.0) * 5e-9;
                    x += radiance * Xbar(nm);
                    y += radiance * Ybar(nm);
                    z += radiance * Zbar(nm);
                }

                // 683 lm/W at 555 nm: XYZ in cd/m² (nits); then XYZ → linear Rec. 709.
                x *= 683.0;
                y *= 683.0;
                z *= 683.0;
                double r = 3.2406 * x - 1.5372 * y - 0.4986 * z;
                double g = -0.9689 * x + 1.8758 * y + 0.0415 * z;
                double b = 0.0557 * x - 0.2040 * y + 1.0570 * z;
                _table[i] = new Color((float)System.Math.Max(0, r), (float)System.Math.Max(0, g), (float)System.Math.Max(0, b), 1f);
            }
        }

        /// <summary>Radiance of a surface of emissivity <paramref name="emissivity"/> at <paramref name="kelvin"/>, linear RGB nits (black below 500 K).</summary>
        public Color Radiance(float kelvin, float emissivity)
        {
            if (!(kelvin > MinTemperature))
            {
                return Color.black;
            }

            float f = (Mathf.Min(kelvin, MaxTemperature) - MinTemperature) / (MaxTemperature - MinTemperature) * (Steps - 1);
            int i = Mathf.Min((int)f, Steps - 2);
            Color c = Color.Lerp(_table[i], _table[i + 1], f - i);
            return new Color(c.r * emissivity, c.g * emissivity, c.b * emissivity, 1f);
        }

        static double Lobe(double nm, double mean, double below, double above)
        {
            double t = (nm - mean) / (nm < mean ? below : above);
            return System.Math.Exp(-0.5 * t * t);
        }

        static double Xbar(double nm) => 1.056 * Lobe(nm, 599.8, 37.9, 31.0) + 0.362 * Lobe(nm, 442.0, 16.0, 26.7) - 0.065 * Lobe(nm, 501.1, 20.4, 26.2);

        static double Ybar(double nm) => 0.821 * Lobe(nm, 568.8, 46.9, 40.5) + 0.286 * Lobe(nm, 530.9, 16.3, 31.1);

        static double Zbar(double nm) => 1.217 * Lobe(nm, 437.0, 11.8, 36.0) + 0.681 * Lobe(nm, 459.0, 26.0, 13.8);
    }
}
