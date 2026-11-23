namespace Spatium.Core.Vehicles
{
    /// <summary>A tank's runtime state.</summary>
    public sealed class TankModuleState : IPartModuleState, ITankModuleReader, ISystemStateCapture
    {
        public TankModuleState(double amount)
        {
            Amount = amount;
        }

        public double Amount { get; set; }

        public int Capture(double[] buffer, int at)
        {
            buffer[at] = Amount;
            return at + 1;
        }

        public int Restore(double[] buffer, int at)
        {
            Amount = buffer[at];
            return at + 1;
        }
    }
}
