namespace Spatium.Core.Vehicles
{
    /// <summary>A battery (data for the Power phase, a later milestone).</summary>
    public sealed class BatteryModuleDefinition : IPartModuleDefinition
    {
        public BatteryModuleDefinition(double capacity, double maxPower)
        {
            Capacity = capacity;
            MaxPower = maxPower;
        }

        /// <summary>Stored energy when full, J.</summary>
        public double Capacity { get; }

        /// <summary>Largest charge or discharge rate, W.</summary>
        public double MaxPower { get; }

        public IPartModuleState CreateState() => PassiveModuleState.Instance;
    }
}
