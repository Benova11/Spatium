using Spatium.Core.Bodies;

namespace Spatium.Gameplay.Sites
{
    /// <summary>Where the session's launch site is at a given time, with its surface axes — for placing things in the scene.</summary>
    public interface ILaunchSiteFrame
    {
        BodyId Body { get; }

        SurfaceSiteFrame FrameAt(double time);

        /// <summary>Where the coast drawn around the site runs, metres east of it.</summary>
        double CoastOffsetEast { get; }

        /// <summary>How far from the site the drawn coast reaches, metres.</summary>
        double CoastRange { get; }
    }
}
