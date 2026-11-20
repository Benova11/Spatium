using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Orbits;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Contact
{
    /// <summary>
    /// The reference <see cref="IPadPlacement"/>: the reference point stands at the site's altitude plus the blueprint's
    /// depth below it along the nose axis (<see cref="IVehicleExtents.LowestPoint(VehicleBlueprint, Vector3d)"/>).
    /// </summary>
    public sealed class PadPlacement : IPadPlacement
    {
        readonly IBodyFrames _frames;
        readonly IVehicleExtents _extents;

        public PadPlacement(IBodyFrames frames, IVehicleExtents extents)
        {
            _frames = frames;
            _extents = extents;
        }

        public VehiclePlacement OnPad(VehicleBlueprint blueprint, ILaunchSite site, double time)
        {
            GeodeticCoordinate pad = site.Location;
            double referenceHeight = -_extents.LowestPoint(blueprint, Vector3d.UnitZ);
            var reference = new GeodeticCoordinate(pad.Latitude, pad.Longitude, pad.Altitude + referenceHeight);

            Vector3d position = _frames.SurfacePosition(site.Body, reference, time);
            QuaternionD attitude = _frames.LocalFrameToInertial(site.Body, pad, time);
            Vector3d velocity = _frames.RotationVelocityAt(site.Body, position);
            Vector3d angularVelocity = attitude.Inverse.Rotate(_frames.AngularVelocity(site.Body));
            return new VehiclePlacement(site.Body, new StateVector(position, velocity), attitude, angularVelocity, Situation.Prelaunch);
        }
    }
}
