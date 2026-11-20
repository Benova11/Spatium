namespace Spatium.Core.Vehicles
{
    /// <summary>An ablative heat shield (data for the Thermal phase, a later milestone).</summary>
    public sealed class HeatShieldModuleDefinition : IPartModuleDefinition
    {
        public HeatShieldModuleDefinition(ResourceId ablator, double maxTemperature, double ablationHeat)
        {
            Ablator = ablator;
            MaxTemperature = maxTemperature;
            AblationHeat = ablationHeat;
        }

        /// <summary>The ablator resource (held in a tank module on the same part).</summary>
        public ResourceId Ablator { get; }

        /// <summary>Highest shield surface temperature, K.</summary>
        public double MaxTemperature { get; }

        /// <summary>Heat absorbed per kg of ablator lost, J/kg.</summary>
        public double AblationHeat { get; }

        public IPartModuleState CreateState() => PassiveModuleState.Instance;
    }
}
