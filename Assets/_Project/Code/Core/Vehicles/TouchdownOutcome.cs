namespace Spatium.Core.Vehicles
{
    /// <summary>How a touchdown ended (brief §D; the limits are data: <c>TouchdownLimits</c>).</summary>
    public enum TouchdownOutcome
    {
        /// <summary>Settled upright with every limit kept.</summary>
        Landed,

        /// <summary>Settled upright, but a limit was exceeded (sink rate, drift, slope, a bottomed or overloaded leg).</summary>
        HardLanding,

        /// <summary>Settled tilted beyond its static tip angle: it fell over.</summary>
        Tipped,

        /// <summary>Destroyed on contact.</summary>
        Destroyed,
    }
}
