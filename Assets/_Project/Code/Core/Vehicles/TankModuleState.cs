namespace Spatium.Core.Vehicles
{
    /// <summary>A tank's runtime state.</summary>
    public sealed class TankModuleState : IPartModuleState, ITankModuleReader
    {
        public TankModuleState(double amount)
        {
            Amount = amount;
        }

        public double Amount { get; set; }
    }
}
