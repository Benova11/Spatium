using Spatium.Core.Bodies;

namespace Spatium.Gameplay.Sites
{
    /// <summary>The session's launch site: which body it is on and where it is at a given time.</summary>
    public interface ILaunchSite
    {
        BodyId Body { get; }

        GeodeticCoordinate Location { get; }

        SurfaceSiteFrame FrameAt(double time);
    }
}
