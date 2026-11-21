using Spatium.Core.Math;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Contact
{
    /// <summary>
    /// The one seating rule for a vehicle at rest on the ground: it is moved along its local vertical (the radial through its
    /// centre of mass) by a height, attitude kept, and left at rest relative to the turning body — velocity ω × r, angular velocity
    /// ω — with its <see cref="SurfaceAnchor"/> (if set) moved by the same body-fixed displacement, so the surface hold keeps it
    /// where it was put. Callers: <see cref="ContactPhase"/> when a vehicle settles (its hull's penalty sink lifted out), and
    /// <see cref="Terrain.HeightFieldCommitPhase"/> when the ground under a landed vehicle is replaced (moved by the change in
    /// ground height, so its pads and hull keep their seat). Pure; the body's spin and frame arrive as values.
    /// </summary>
    public static class SurfaceSeating
    {
        /// <summary>
        /// Moves <paramref name="vehicle"/> up its local vertical by <paramref name="height"/> (m; negative lowers it) and puts it
        /// at rest on the body. <paramref name="bodySpin"/>: the body's angular velocity, BCI, rad/s; <paramref name="bodyFixedToInertial"/>:
        /// the body's frame at the time of the vehicle's state.
        /// </summary>
        public static void Raise(VehicleState vehicle, double height, Vector3d bodySpin, QuaternionD bodyFixedToInertial)
        {
            Vector3d lift = vehicle.Position.Normalized * height;
            vehicle.Position += lift;
            vehicle.Velocity = Vector3d.Cross(bodySpin, vehicle.Position);
            vehicle.AngularVelocity = vehicle.Attitude.Inverse.Rotate(bodySpin);
            SurfaceAnchor anchor = vehicle.SurfaceAnchor;
            if (anchor.IsSet)
            {
                vehicle.SurfaceAnchor = new SurfaceAnchor(anchor.BodyFixedReferencePosition + bodyFixedToInertial.Inverse.Rotate(lift), anchor.BodyFixedAttitude);
            }
        }
    }
}
