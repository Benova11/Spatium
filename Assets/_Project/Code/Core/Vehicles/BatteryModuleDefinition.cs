namespace Spatium.Core.Vehicles
{
    /// <summary>
    /// A battery (M6 brief §1): capacity and the largest charge rate. The batteries of one vehicle share one bus at a common state of
    /// charge; the efficiencies, the floor and the restart level are <see cref="Power.PowerSettings"/>. Starts full.
    /// </summary>
    public sealed class BatteryModuleDefinition : IPartModuleDefinition
    {
        public BatteryModuleDefinition(double capacity, double maxPower)
        {
            Capacity = System.Math.Max(0, capacity);
            MaxPower = System.Math.Max(0, maxPower);
        }

        /// <summary>Stored energy when full, J.</summary>
        public double Capacity { get; }

        /// <summary>Largest charge rate, W.</summary>
        public double MaxPower { get; }

        public IPartModuleState CreateState() => new BatteryModuleState(Capacity);
    }
}
