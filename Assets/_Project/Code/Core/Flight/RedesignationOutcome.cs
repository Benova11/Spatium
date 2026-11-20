namespace Spatium.Core.Flight
{
    /// <summary>What a landing-site redesignation did (UX §7.5), a stable id.</summary>
    public enum RedesignationOutcome
    {
        /// <summary>The site moved; DESCENT flies to it from the next step.</summary>
        Moved = 0,

        /// <summary>DESCENT is not in APPROACH (redesignation is an APPROACH command).</summary>
        NotInApproach = 1,

        /// <summary>Below the redesignation floor (radar altitude): the site stays.</summary>
        BelowFloor = 2,

        /// <summary>Beyond the reachable footprint: "Site beyond reach - 1.8 km downrange, 1.2 km reachable".</summary>
        BeyondReach = 3,
    }
}
