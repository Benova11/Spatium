namespace Spatium.Core.Bodies
{
    /// <summary>A launch site: a named pad on a body. Its altitude is the pad surface (where a vehicle's bottom stands).</summary>
    public interface ILaunchSite
    {
        /// <summary>Stable id.</summary>
        string Id { get; }

        /// <summary>Display name.</summary>
        string Name { get; }

        /// <summary>The body the pad is on.</summary>
        BodyId Body { get; }

        /// <summary>Pad centre: latitude, longitude (rad) and the pad surface's altitude above the reference radius (m).</summary>
        GeodeticCoordinate Location { get; }
    }
}
