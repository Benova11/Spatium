namespace Spatium.Core.Planning
{
    /// <summary>
    /// What a vehicle targets (UX §2.1, §7.4, §12 <c>target.kind {none, body, site}</c>); vehicles are out in M4.
    /// </summary>
    public enum TargetKind
    {
        /// <summary>No target.</summary>
        None = 0,

        /// <summary>A celestial body.</summary>
        Body = 1,

        /// <summary>A landing site: a body-fixed point (latitude, longitude) on a body (UX §7.4; the DESCENT program's target).</summary>
        Site = 2,
    }
}
