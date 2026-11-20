namespace Spatium.Core.Simulation
{
    /// <summary>
    /// Times a rails jump must stop at (manoeuvre burns, from the flight computer later). Reaching one drops warp to ×1.
    /// </summary>
    public interface IWarpEventSchedule
    {
        /// <summary>The first scheduled time strictly after <paramref name="after"/>, if any.</summary>
        bool TryGetNextEvent(double after, out double time);
    }
}
