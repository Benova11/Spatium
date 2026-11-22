using Spatium.Core.Math;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// The one rule for how fast a vehicle may be turned, from its authority now and its <see cref="AttitudeLimits"/> (the
    /// attitude controller flies it; <see cref="IAttitudeAuthority.OrientTime"/> forecasts with it):
    /// <list type="bullet">
    /// <item>α_axis = available torque / moment of inertia per vehicle axis; α_w the weakest axis, α_py the weaker of pitch and yaw,
    /// each counted only up to what the loop's bandwidth uses, ω_max²·θ_sat.</item>
    /// <item>Controller: natural frequency ω_n = min(√(α_w / θ_sat), ω_max) — the stiffness the authority gives, so an
    /// aerodynamically unstable launcher stays held — and the demand capped at α_c = min(α_w, limit).</item>
    /// <item>Command shaping: the commanded direction accelerates at α_s = share · α_c (inside what the loop may ask for, roll's
    /// share of a turn included; none without pitch/yaw authority) and turns at no more than
    /// ω_s = min(limit, √(2 α_s θ_sat)) — the rate the vehicle can stop from within the saturation angle, the default for
    /// vehicles without a limit of their own.</item>
    /// </list>
    /// θ_sat, ω_max and the share are <see cref="AttitudeControllerSettings"/>.
    /// </summary>
    public readonly struct SlewProfile
    {
        SlewProfile(double naturalFrequency, double controlAcceleration, double slewAcceleration, double slewRate)
        {
            NaturalFrequency = naturalFrequency;
            ControlAcceleration = controlAcceleration;
            SlewAcceleration = slewAcceleration;
            SlewRate = slewRate;
        }

        /// <summary>The profile for <paramref name="availableTorque"/> (per vehicle axis, N·m) on <paramref name="inertia"/>.</summary>
        public static SlewProfile For(AttitudeControllerSettings settings, Vector3d availableTorque, in Matrix3d inertia, in AttitudeLimits limits)
        {
            double pitchYaw = Weakest(Weakest(double.PositiveInfinity, availableTorque.X, inertia.M00), availableTorque.Y, inertia.M11);
            double weakest = Weakest(pitchYaw, availableTorque.Z, inertia.M22);
            if (double.IsPositiveInfinity(weakest))
            {
                return default;
            }

            // Authority past what the loop's bandwidth uses (ω_max² θ_sat) is not counted: a command shaped faster than the loop
            // can follow would be overshot.
            double usable = settings.MaxNaturalFrequency * settings.MaxNaturalFrequency * settings.SaturationAngle;
            weakest = System.Math.Min(weakest, usable);
            pitchYaw = System.Math.Min(pitchYaw, usable);
            double omegaN = System.Math.Sqrt(weakest / settings.SaturationAngle);
            double control = System.Math.Min(weakest, limits.MaxAngularAcceleration);
            double slewAcceleration = double.IsPositiveInfinity(pitchYaw) ? 0 : settings.SlewAccelerationShare * control;
            double slewRate = System.Math.Min(limits.MaxSlewRate, System.Math.Sqrt(2 * slewAcceleration * settings.SaturationAngle));
            return new SlewProfile(omegaN, control, slewAcceleration, slewRate);
        }

        /// <summary>False when no axis has authority (the controller then commands nothing).</summary>
        public bool HasAuthority => NaturalFrequency > 0;

        /// <summary>ω_n, rad/s.</summary>
        public double NaturalFrequency { get; }

        /// <summary>α_c: the largest angular acceleration the controller asks for, rad/s².</summary>
        public double ControlAcceleration { get; }

        /// <summary>α_s: the commanded direction's angular acceleration, rad/s².</summary>
        public double SlewAcceleration { get; }

        /// <summary>ω_s: the commanded direction's largest turn rate, rad/s.</summary>
        public double SlewRate { get; }

        /// <summary>
        /// The commanded direction's time to turn <paramref name="angle"/> (rad) from rest to rest, s: a triangle at α_s, or a
        /// trapezoid capped at ω_s. Infinite without pitch/yaw authority. The vehicle follows a few 1/ω_n behind.
        /// </summary>
        public double TimeFor(double angle)
        {
            if (!(angle > 0))
            {
                return 0;
            }

            if (!(SlewAcceleration > 0) || !(SlewRate > 0))
            {
                return double.PositiveInfinity;
            }

            return angle <= SlewRate * SlewRate / SlewAcceleration
                ? 2 * System.Math.Sqrt(angle / SlewAcceleration)
                : angle / SlewRate + SlewRate / SlewAcceleration;
        }

        static double Weakest(double current, double torque, double moment) =>
            torque > 0 && moment > 0 ? System.Math.Min(current, torque / moment) : current;
    }
}
