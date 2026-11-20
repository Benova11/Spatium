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

        /// <summary>
        /// The design values. Saturation at 0.2 rad (11.5°): with slender-body lift a bare launcher is aerodynamically
        /// unstable, and LV-1's destabilising moment near max-Q grows by ≈ 19 MN·m per radian of angle of attack — about
        /// the stiffness a 0.5 rad saturation gives its gimbals (≈ 21 MN·m/rad), which let it drift to 10° at max-Q. At
        /// 0.2 rad the loop is 2.5× stiffer than the airframe's instability.
        /// </summary>
        public static AttitudeControllerSettings Default => new AttitudeControllerSettings(0.2, 4.0);

        /// <summary>
        /// Attitude error, rad, at which the proportional demand alone uses the full available torque of the weakest
        /// axis. Smaller is stiffer; larger is gentler. Sets the natural frequency ω_n = √(α_max / angle).
        /// </summary>
        public double SaturationAngle { get; }

        /// <summary>Upper bound on ω_n, rad/s, keeping the loop well inside the fixed step's stability (ω_n·dt ≪ 1).</summary>
        public double MaxNaturalFrequency { get; }
    }
}
