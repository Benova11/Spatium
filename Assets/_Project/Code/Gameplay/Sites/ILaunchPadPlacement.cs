namespace Spatium.Gameplay.Sites
{
    /// <summary>
    /// Where the session's pad set stands, read-only (Sprint 6 T2; one home for the numbers the pad's pieces, the site's ground and its
    /// cloud are placed by): the pad set the vehicle launches from, and its pad frame's place relative to the launch site's point (where
    /// the vehicle's lowest point rests, the launch-site definition's altitude above sea level).
    /// </summary>
    public interface ILaunchPadPlacement
    {
        /// <summary>The pad set the session's vehicle stands on (<see cref="ILaunchFacilitySelection"/>).</summary>
        LaunchFacilityAsset Facility { get; }

        /// <summary>
        /// Height of the pad frame's origin (the apron's top under the vehicle axis) above the launch site's point, m: the engines'
        /// overhang below the stack bottom, less the mount's vehicle-plane height (negative: the apron is below the engines).
        /// </summary>
        double PadFrameHeight { get; }

        /// <summary>Height of the apron's top above sea level, m (the site's altitude plus <see cref="PadFrameHeight"/>).</summary>
        double ApronAltitude { get; }

        /// <summary>Height of the launch site's point above sea level, m (the launch-site definition's).</summary>
        double SiteAltitude { get; }
    }
}
