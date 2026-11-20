using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Gameplay.Bodies;

namespace Spatium.Gameplay.Sites
{
    /// <inheritdoc />
    public sealed class LaunchSite : ILaunchSite
    {
        readonly IBodyFrames _frames;

        public LaunchSite(UniverseAsset universe, IBodyFrames frames)
        {
            _frames = frames;
            Body = BodyDefinitionMapper.IdOf(universe.LaunchBody);
            Location = new GeodeticCoordinate(
                universe.LaunchLatitudeDegrees * MathD.DegreesToRadians,
                universe.LaunchLongitudeDegrees * MathD.DegreesToRadians,
                universe.LaunchAltitude);
        }

        public BodyId Body { get; }

        public GeodeticCoordinate Location { get; }

        public SurfaceSiteFrame FrameAt(double time)
        {
            Vector3d position = _frames.SurfacePosition(Body, Location, time);
            Vector3d up = position.Normalized;
            Vector3d axis = _frames.BodyFixedToInertial(Body, time).Rotate(Vector3d.UnitZ);
            Vector3d east = Vector3d.Cross(axis, up).Normalized;
            Vector3d north = Vector3d.Cross(up, east);
            return new SurfaceSiteFrame(position, east, north, up);
        }
    }
}
