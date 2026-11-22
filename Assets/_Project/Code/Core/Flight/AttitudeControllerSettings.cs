using System;

namespace Spatium.Core.Flight
{
    /// <summary>The attitude controller's tunables (one home; the engine side maps them from an asset).</summary>
    public sealed class AttitudeControllerSettings
    {
        public AttitudeControllerSettings(double saturationAngle, double maxNaturalFrequency, double slewAccelerationShare, double disturbanceTimeConstant)
        {
            if (!(saturationAngle > 0)) throw new ArgumentOutOfRangeException(nameof(saturationAngle));
            if (!(maxNaturalFrequency > 0)) throw new ArgumentOutOfRangeException(nameof(maxNaturalFrequency));
            if (!(slewAccelerationShare > 0) || slewAccelerationShare > 1) throw new ArgumentOutOfRangeException(nameof(slewAccelerationShare));
            SaturationAngle = saturationAngle;
            MaxNaturalFrequency = maxNaturalFrequency;
            if (!(disturbanceTimeConstant > 0)) throw new ArgumentOutOfRangeException(nameof(disturbanceTimeConstant));
            SlewAccelerationShare = slewAccelerationShare;
            DisturbanceTimeConstant = disturbanceTimeConstant;
        }

        /// <summary>
        /// The design values. Saturation at 0.2 rad (11.5°): with slender-body lift a bare launcher is aerodynamically
        /// unstable, and LV-1's destabilising moment near max-Q grows by ≈ 19 MN·m per radian of angle of attack — about
        /// the stiffness a 0.5 rad saturation gives its gimbals (≈ 21 MN·m/rad), which let it drift to 10° at max-Q. At
        /// 0.2 rad the loop is 2.5× stiffer than the airframe's instability. The command is shaped with 80 % of the authority, the
        /// rest kept for the loop to hold it against disturbances (air, thrust misalignment, a staging). The disturbance estimate
        /// follows over 1 s: 50 steps, slow enough to ride through a separation's one-step kick, fast against the air's change
        /// over a gravity turn.
        /// </summary>
        public static AttitudeControllerSettings Default => new AttitudeControllerSettings(0.2, 4.0, 0.8, 1.0);

        /// <summary>
        /// Attitude error, rad, at which the proportional demand alone uses the full available torque of the weakest
        /// axis. Smaller is stiffer; larger is gentler. Sets the natural frequency ω_n = √(α_max / angle).
        /// </summary>
        public double SaturationAngle { get; }

        /// <summary>Upper bound on ω_n, rad/s, keeping the loop well inside the fixed step's stability (ω_n·dt ≪ 1).</summary>
        public double MaxNaturalFrequency { get; }

        /// <summary>
        /// The share of the weaker pitch/yaw angular acceleration (or of the vehicle's limit) the shaped command accelerates at,
        /// 0–1 (<see cref="SlewProfile"/>).
        /// </summary>
        public double SlewAccelerationShare { get; }

        /// <summary>
        /// Time constant of the disturbance estimate's low-pass filter, s (<see cref="DisturbanceEstimate"/>): the torque the loop
        /// counters in full on top of its capped demand.
        /// </summary>
        public double DisturbanceTimeConstant { get; }
    }
}
