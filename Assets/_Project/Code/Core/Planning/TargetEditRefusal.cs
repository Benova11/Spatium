namespace Spatium.Core.Planning
{
    /// <summary>Why <see cref="ITargetEditor"/> would not change a vehicle's target (a stable id the UI words).</summary>
    public enum TargetEditRefusal
    {
        /// <summary>The edit is accepted.</summary>
        None = 0,

        /// <summary>No such vehicle.</summary>
        UnknownVehicle = 1,

        /// <summary>The body is not in the catalog.</summary>
        UnknownBody = 2,

        /// <summary>A site with a latitude outside ±90° or a non-finite angle.</summary>
        InvalidSite = 3,

        /// <summary>
        /// DESCENT is flying the site (engaged past ARMED): the site moves only by redesignation (<c>Flight.IDescentCommands</c>), within
        /// the reachable footprint (S4 T11).
        /// </summary>
        SiteFlownByDescent = 4,
    }
}
