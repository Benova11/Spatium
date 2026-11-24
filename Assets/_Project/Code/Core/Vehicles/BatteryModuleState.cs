namespace Spatium.Core.Vehicles
{
    /// <summary>A battery's stored energy, J (saved).</summary>
    public sealed class BatteryModuleState : IPartModuleState, ISystemStateCapture
    {
        /// <summary>For a save's reader (S6 gate-4 S4): a field the file lacks keeps this default.</summary>
        BatteryModuleState()
        {
        }

        public BatteryModuleState(double energy)
        {
            Energy = energy;
        }

        public double Energy { get; set; }

        public int CaptureLength => 1;

        public int Capture(double[] buffer, int at)
        {
            buffer[at] = Energy;
            return at + 1;
        }

        public int Restore(double[] buffer, int at)
        {
            Energy = buffer[at];
            return at + 1;
        }
    }
}
