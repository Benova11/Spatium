namespace Spatium.Core.Vehicles
{
    /// <summary>Life support per seated crew member (data for the LifeSupport phase, a later milestone).</summary>
    public sealed class LifeSupportModuleDefinition : IPartModuleDefinition
    {
        public LifeSupportModuleDefinition(double oxygenRate, double waterRate, double foodRate, double power)
        {
            OxygenRate = oxygenRate;
            WaterRate = waterRate;
            FoodRate = foodRate;
            Power = power;
        }

        /// <summary>Oxygen consumed per crew member, kg/s.</summary>
        public double OxygenRate { get; }

        /// <summary>Water consumed per crew member, kg/s.</summary>
        public double WaterRate { get; }

        /// <summary>Food consumed per crew member, kg/s.</summary>
        public double FoodRate { get; }

        /// <summary>Electrical draw, W.</summary>
        public double Power { get; }

        public IPartModuleState CreateState() => PassiveModuleState.Instance;
    }
}
