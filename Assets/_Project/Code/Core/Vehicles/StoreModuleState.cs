namespace Spatium.Core.Vehicles
{
    /// <summary>A consumable store's amount left, kg (saved).</summary>
    public sealed class StoreModuleState : IPartModuleState, ISystemStateCapture
    {
        public StoreModuleState(double amount)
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
