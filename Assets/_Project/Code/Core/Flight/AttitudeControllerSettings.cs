using System;

namespace Spatium.Core.Flight
{
    /// <summary>The attitude controller's tunables (one home; the engine side maps them from an asset).</summary>
    public sealed class AttitudeControllerSettings
    {
        public AttitudeControllerSettings(double saturationAngle, double maxNaturalFrequency)
        {
            if (!(saturationAngle > 0)) throw new ArgumentOutOfRangeException(nameof(saturationAngle));
            if (!(maxNaturalFrequency > 0)) throw new ArgumentOutOfRangeException(nameof(maxNaturalFrequency));
            SaturationAngle = saturationAngle;
            MaxNaturalFrequency = maxNaturalFrequency;
        }

        /// <summary>The design values.</summary>
        public static AttitudeControllerSettings Default => new AttitudeControllerSettings(0.5, 4.0);

        /// <summary>
        /// Attitude error, rad, at which the proportional demand alone uses the full available torque of the weakest
        /// axis. Smaller is stiffer; larger is gentler. Sets the natural frequency ω_n = √(α_max / angle).
        /// </summary>
        public double SaturationAngle { get; }

        /// <summary>Upper bound on ω_n, rad/s, keeping the loop well inside the fixed step's stability (ω_n·dt ≪ 1).</summary>
        public double MaxNaturalFrequency { get; }
    }
}
