namespace Spatium.Core.Vehicles
{
    /// <summary>
    /// A heat shield's runtime state (saved; written by <c>Thermal.ThermalPhase</c>): the stagnation flux (total, and its radiative part)
    /// and surface temperature the last step, the heat loads so far, how long the flux has been over the limit, and the peak flux. The
    /// ablator left is the shield part's tank (the resource path carries the mass and centre of mass).
    /// </summary>
    public sealed class HeatShieldModuleState : IPartModuleState
    {
        /// <summary>Total stagnation flux (convective cold wall + radiative) the last step, W/m²; 0 out of the flow.</summary>
        public double StagnationFlux { get; set; }

        /// <summary>Its radiative part, W/m² (S5 T9).</summary>
        public double RadiativeFlux { get; set; }

        /// <summary>The shield's surface temperature the last step, K (radiative equilibrium, capped at its limit).</summary>
        public double SurfaceTemperature { get; set; }

        /// <summary>∫ total q̇_stag dt so far, J/m².</summary>
        public double HeatLoad { get; set; }

        /// <summary>∫ radiative q̇_stag dt so far, J/m² (S5 T9).</summary>
        public double RadiativeHeatLoad { get; set; }

        /// <summary>The highest total stagnation flux so far, W/m².</summary>
        public double PeakFlux { get; set; }

        /// <summary>Ablator burned so far, kg.</summary>
        public double AblatorUsed { get; set; }

        /// <summary>How long the flux has been over the shield's limit without a break, s.</summary>
        public double OverLimitTime { get; set; }
    }
}
