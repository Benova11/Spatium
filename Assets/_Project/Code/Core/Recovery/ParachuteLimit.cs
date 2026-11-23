namespace Spatium.Core.Recovery
{
    /// <summary>Which deploy limit a parachute set is outside (UX §10.1 envelope "first violation"); in checking order.</summary>
    public enum ParachuteLimit
    {
        None,

        /// <summary>Dynamic pressure over the limit: deploying now tears the canopies.</summary>
        DynamicPressure,

        /// <summary>Mach over the limit: deploying now tears the canopies.</summary>
        Mach,

        /// <summary>Above the deploy band.</summary>
        AboveBand,

        /// <summary>Below the deploy band.</summary>
        BelowBand,

        /// <summary>Out of the air (no flow to open a canopy).</summary>
        NoAir,
    }
}
