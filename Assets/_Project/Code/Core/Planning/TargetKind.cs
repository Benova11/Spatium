namespace Spatium.Core.Planning
{
    /// <summary>
    /// What a vehicle targets (UX §2.1). Open for growth: the landing site (a body-fixed point, UX §7.4) joins as
    /// <c>Site</c> when it lands, together with the readout code that handles it; vehicles are out in M4.
    /// </summary>
    public enum TargetKind
    {
        /// <summary>No target.</summary>
        None = 0,

        /// <summary>A celestial body.</summary>
        Body = 1,
    }
}
