using Spatium.Core.Math;

namespace Spatium.Core.Vehicles
{
    /// <summary>
    /// The state point follows the centre of mass (see <see cref="IStatePointRecentring"/>). Only the state point moves:
    /// the attitude and angular velocity are the rigid body's and stay as they are (mass leaving with its own local velocity
    /// exerts no torque on what remains); part placements, the <see cref="SurfaceAnchor"/> and
    /// <see cref="VehicleState.PreviousReferencePosition"/> are all measured from the vehicle-frame origin, which this does
    /// not move. The centre of mass comes from <see cref="IMassProperties"/>, so the caller marks the mass stale first.
    /// </summary>
    public sealed class StatePointRecentring : IStatePointRecentring
    {
        readonly IMassProperties _mass;

        public StatePointRecentring(IMassProperties mass)
        {
            _mass = mass;
        }

        public void Recentre(VehicleState vehicle, Vector3d previousCentreOfMass)
        {
            Vector3d shift = _mass.Get(vehicle).CentreOfMass - previousCentreOfMass;
            vehicle.Position += vehicle.Attitude.Rotate(shift);
            vehicle.Velocity += vehicle.Attitude.Rotate(Vector3d.Cross(vehicle.AngularVelocity, shift));
        }
    }
}
