using Spatium.Core.Math;
using UnityEngine;

namespace Spatium.Gameplay.Sky
{
    /// <summary>
    /// Sunlight in the air, for the effects HDRP does not light (the spray's and the smoke's brightness; the surfaces themselves are lit
    /// by HDRP): one home for the approximation (rules §9). The direct beam through the air — Meinel's transmittance 0.7^(m^0.678) with
    /// Kasten–Young's air mass m, reddened per channel as Rayleigh scattering takes the blue first — and the sky's diffuse share; fading
    /// through civil twilight to none. Pure.
    /// </summary>
    public static class SurfaceSunlight
    {
        // How much more each channel is scattered than the luminance-weighted mean (red, green, blue): Rayleigh's λ⁻⁴, softened by aerosol.
        static readonly Vector3 ChannelDepth = new Vector3(0.62f, 0.96f, 1.62f);
        static readonly Vector3 SkyColour = new Vector3(0.78f, 0.9f, 1.18f);

        /// <summary>
        /// Sunlight on a level surface at sea level, lux, at the Sun's elevation sine <paramref name="sinElevation"/> and the Sun's
        /// illuminance above the air <paramref name="illuminance"/>: the direct beam on the level surface plus the sky's diffuse share.
        /// </summary>
        public static double OnLevelGround(double sinElevation, double illuminance)
        {
            double degrees = System.Math.Asin(MathD.Clamp(sinElevation, -1.0, 1.0)) * MathD.RadiansToDegrees;
            if (degrees < -6.0)
            {
                return 0.0;
            }

            double up = System.Math.Max(0.0, sinElevation);
            double direct = illuminance * up * Transmittance(degrees, 1.0);
            return direct + Diffuse(degrees, up, illuminance, 1.0);
        }

        /// <summary>
        /// The light at a point in the air (rgb lux): the direct beam on a surface square to the Sun after the air above
        /// (<paramref name="pressureFraction"/>: 1 at sea level, 0 in space) times how much of the Sun is above the horizon there
        /// (<paramref name="visible"/>, 0–1), and the sky's diffuse share (less of it higher up, none in space).
        /// </summary>
        public static void InAir(double sinElevation, double illuminance, double pressureFraction, double visible, out Vector3 sun, out Vector3 sky)
        {
            double degrees = System.Math.Asin(MathD.Clamp(sinElevation, -1.0, 1.0)) * MathD.RadiansToDegrees;
            double p = MathD.Clamp01(pressureFraction);
            double transmittance = Transmittance(System.Math.Max(degrees, 0.5), p);
            float beam = (float)(illuminance * MathD.Clamp01(visible));
            // Each channel: T^k, the luminance-weighted mean staying near T.
            sun = new Vector3(beam * Mathf.Pow((float)transmittance, ChannelDepth.x), beam * Mathf.Pow((float)transmittance, ChannelDepth.y),
                beam * Mathf.Pow((float)transmittance, ChannelDepth.z));
            float diffuse = degrees < -6.0 ? 0f : (float)Diffuse(degrees, System.Math.Max(0.0, sinElevation), illuminance, p);
            sky = SkyColour * diffuse;
        }

        /// <summary>The beam's transmittance through the air at <paramref name="degrees"/> elevation with <paramref name="pressure"/> of sea level's.</summary>
        static double Transmittance(double degrees, double pressure)
        {
            double up = System.Math.Max(0.0, System.Math.Sin(degrees * MathD.DegreesToRadians));
            double mass = pressure / (up + 0.50572 * System.Math.Pow(System.Math.Max(0.0, degrees) + 6.07995, -1.6364));
            return System.Math.Pow(0.7, System.Math.Pow(mass, 0.678));
        }

        static double Diffuse(double degrees, double up, double illuminance, double pressure) =>
            pressure * (0.11 * illuminance * System.Math.Sqrt(up) + 0.004 * illuminance * MathD.Clamp01((degrees + 6.0) / 6.0));
    }
}
