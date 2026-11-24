namespace Spatium.Core.Vehicles
{
    /// <summary>A consumable store's amount left, kg (saved).</summary>
    public sealed class StoreModuleState : IPartModuleState, ISystemStateCapture
    {
        /// <summary>For a save's reader (S6 gate-4 S4): a field the file lacks keeps this default.</summary>
        StoreModuleState()
        {
        }

        public StoreModuleState(double amount)
        {
            Amount = amount;
        }

        public double Amount { get; set; }

        public int CaptureLength => 1;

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
