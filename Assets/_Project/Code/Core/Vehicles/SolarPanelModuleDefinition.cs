namespace Spatium.Core.Vehicles
{
    /// <summary>A solar array (data for the Power phase, a later milestone).</summary>
    public sealed class SolarPanelModuleDefinition : IPartModuleDefinition
    {
        public SolarPanelModuleDefinition(double area, double efficiency)
        {
            Area = area;
            Efficiency = efficiency;
        }

        /// <summary>Cell area, m².</summary>
        public double Area { get; }

        /// <summary>Conversion efficiency, 0..1 (power = flux × area × efficiency × cos incidence).</summary>
        public double Efficiency { get; }

        public IPartModuleState CreateState() => PassiveModuleState.Instance;
    }
}
