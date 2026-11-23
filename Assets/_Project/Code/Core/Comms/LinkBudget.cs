using Spatium.Core.Math;

namespace Spatium.Core.Comms
{
    /// <summary>
    /// The minimal link budget's closed forms (M6 brief §3): aperture gain G = η(πD/λ)², free-space loss L = (4πd/λ)², and
    /// C/N₀ = P_t + G_t + G_r − L_fs − L_pol − 10 log₁₀(k·T_sys), all in dB; light time d/c.
    /// </summary>
    public static class LinkBudget
    {
        /// <summary>The gain of a dish of <paramref name="diameter"/> m at <paramref name="efficiency"/> and <paramref name="frequency"/> Hz, dBi (0 for an omni).</summary>
        public static double ApertureGain(double diameter, double efficiency, double frequency)
        {
            if (!(diameter > 0) || !(efficiency > 0) || !(frequency > 0))
            {
                return 0;
            }

            double x = System.Math.PI * diameter * frequency / PhysicalConstants.SpeedOfLight;
            return 10 * System.Math.Log10(efficiency * x * x);
        }

        /// <summary>Free-space path loss over <paramref name="distance"/> m at <paramref name="frequency"/> Hz, dB.</summary>
        public static double FreeSpaceLoss(double distance, double frequency) =>
            20 * System.Math.Log10(4 * System.Math.PI * distance * frequency / PhysicalConstants.SpeedOfLight);

        /// <summary>C/N₀, dB-Hz.</summary>
        public static double CarrierToNoise(double transmitPower, double transmitGain, double receiveGain, double pathLoss, double otherLoss, double noiseTemperature) =>
            10 * System.Math.Log10(transmitPower) + transmitGain + receiveGain - pathLoss - otherLoss - 10 * System.Math.Log10(PhysicalConstants.Boltzmann * noiseTemperature);

        /// <summary>One-way light time over <paramref name="distance"/> m, s.</summary>
        public static double LightTime(double distance) => distance / PhysicalConstants.SpeedOfLight;
    }
}
