namespace Spatium.Core.Simulation
{
    /// <summary>
    /// The one rule for how fast time may run now. The HUD prints <see cref="Current"/>; the coordinator clamps the
    /// requested rate to the same value every frame.
    /// </summary>
    public interface IWarpLimits
    {
        /// <summary>The limit for the universe as it is now.</summary>
        WarpLimit Current();
    }
}
