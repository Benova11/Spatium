namespace Spatium.Core.Math
{
    /// <summary>The one home of Core's physical constants (SI). Definitions (bodies, parts) carry everything else.</summary>
    public static class PhysicalConstants
    {
        /// <summary>Standard gravity g0, m/s² (exact) — the definition of specific impulse in seconds.</summary>
        public const double StandardGravity = 9.80665;

        /// <summary>Standard sea-level pressure, Pa (exact) — the pressure at which a sea-level Isp is quoted.</summary>
        public const double StandardSeaLevelPressure = 101325.0;
    }
}
