namespace Spatium.Core.Simulation
{
    /// <summary>Nothing scheduled.</summary>
    public sealed class NullWarpEventSchedule : IWarpEventSchedule
    {
        public bool TryGetNextEvent(double after, out double time)
        {
            time = double.PositiveInfinity;
            return false;
        }
    }
}
