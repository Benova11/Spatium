using System;

namespace Spatium.Core.Comms
{
    /// <summary>
    /// The minimal link budget's tunables (M6 brief §3; one home, mapped from the simulation settings asset): the receiver's system noise
    /// temperature, the polarisation and pointing loss, the E_b/N₀ a bit needs, the HIGH tier's data rate and the LOW tier's C/N₀, and the
    /// sampling step of the AOS/LOS search.
    /// </summary>
    public sealed class CommsSettings
    {
        public CommsSettings(double systemNoiseTemperature, double lossDecibels, double requiredEbN0, double highRate, double lowCarrierToNoise, double sampleStep)
        {
            if (!(systemNoiseTemperature > 0) || !(highRate > 0) || !(sampleStep > 0)) throw new ArgumentOutOfRangeException(nameof(systemNoiseTemperature));
            SystemNoiseTemperature = systemNoiseTemperature;
            LossDecibels = lossDecibels;
            RequiredEbN0 = requiredEbN0;
            HighRate = highRate;
            LowCarrierToNoise = lowCarrierToNoise;
            SampleStep = sampleStep;
        }

        public static CommsSettings Default { get; } = new CommsSettings(100.0, 3.0, 6.0, 1e6, 40.0, 60.0);

        /// <summary>T_sys, K.</summary>
        public double SystemNoiseTemperature { get; }

        /// <summary>Polarisation and pointing loss, dB.</summary>
        public double LossDecibels { get; }

        /// <summary>E_b/N₀ needed, dB.</summary>
        public double RequiredEbN0 { get; }

        /// <summary>HIGH at or above this data rate, bit/s.</summary>
        public double HighRate { get; }

        /// <summary>LOW at or above this C/N₀, dB-Hz.</summary>
        public double LowCarrierToNoise { get; }

        /// <summary>The AOS/LOS search's sample step, s.</summary>
        public double SampleStep { get; }

        /// <summary>The data rate a C/N₀ (dB-Hz) carries, bit/s.</summary>
        public double DataRate(double carrierToNoise) => System.Math.Pow(10, (carrierToNoise - RequiredEbN0) / 10);
    }
}
