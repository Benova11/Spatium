namespace Spatium.Core.Math
{
    /// <summary>The one home of Core's physical constants (SI). Definitions (bodies, parts) carry everything else.</summary>
    public static class PhysicalConstants
    {
        /// <summary>Standard gravity g0, m/s² (exact) — the definition of specific impulse in seconds.</summary>
        public const double StandardGravity = 9.80665;

        /// <summary>Standard sea-level pressure, Pa (exact) — the pressure at which a sea-level Isp is quoted.</summary>
        public const double StandardSeaLevelPressure = 101325.0;

        /// <summary>The Stefan–Boltzmann constant σ, W/(m²·K⁴) (CODATA 2018, exact from h, c and k): radiated flux εσT⁴.</summary>
        public const double StefanBoltzmann = 5.670374419e-8;

        /// <summary>The speed of light in vacuum c, m/s (exact): signal light time and wavelength.</summary>
        public const double SpeedOfLight = 299792458.0;

        /// <summary>The Boltzmann constant k, J/K (exact, SI 2019): a receiver's noise density k·T_sys.</summary>
        public const double Boltzmann = 1.380649e-23;

        /// <summary>The molar gas constant R, J/(mol·K) (exact, SI 2019): a cabin gas's partial pressure p = mRT/(MV).</summary>
        public const double GasConstant = 8.314462618;

        /// <summary>Molar mass of O₂, kg/mol.</summary>
        public const double OxygenMolarMass = 0.0319988;

        /// <summary>Molar mass of CO₂, kg/mol.</summary>
        public const double CarbonDioxideMolarMass = 0.0440095;
    }
}
