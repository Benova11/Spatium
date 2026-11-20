using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Gameplay.Bodies;

namespace Spatium.Gameplay.Sites
{
    /// <inheritdoc />
    public sealed class LaunchSiteFrame : ILaunchSiteFrame
    {
        readonly ILaunchSite _site;
        readonly IBodyFrames _frames;

        public LaunchSiteFrame(ILaunchSite site, IBodyFrames frames, UniverseAsset universe)
        {
            _site = site;
            _frames = frames;
            CoastOffsetEast = universe.CoastOffsetEast;
            CoastRange = universe.CoastRange;
        }

        public BodyId Body => _site.Body;

        public double CoastOffsetEast { get; }

        public double CoastRange { get; }

        public SurfaceSiteFrame FrameAt(double time)
        {
            // The local surface frame is X east, Y north, Z up (IBodyFrames).
            QuaternionD local = _frames.LocalFrameToInertial(_site.Body, _site.Location, time);
            return new SurfaceSiteFrame(
                _frames.SurfacePosition(_site.Body, _site.Location, time),
                local.Rotate(Vector3d.UnitX), local.Rotate(Vector3d.UnitY), local.Rotate(Vector3d.UnitZ));
        }
    }
}
