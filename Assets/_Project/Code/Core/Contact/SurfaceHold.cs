using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Contact
{
    /// <summary>
    /// Holds a vehicle on the pad (<see cref="Situation.Prelaunch"/>, clamps not released) or on the ground
    /// (<see cref="Situation.Landed"/>, <see cref="Situation.Splashed"/>): its <see cref="SurfaceAnchor"/> (vehicle-frame
    /// origin and attitude in the body-fixed frame) is captured from the state the first time it is held, and every step
    /// re-derives the inertial state from it at the step's end — position, attitude rotating with the body, velocity ω × r
    /// and angular velocity ω. Exact at any step size and free of drift; the centre of mass may move within the vehicle as
    /// propellant drains while the reference point stays put.
    /// </summary>
    public sealed class SurfaceHold : IVehicleHold
    {
        readonly IBodyFrames _frames;
        readonly IMassPropertiesRecorder _mass;

        public SurfaceHold(IBodyFrames frames, IMassPropertiesRecorder mass)
        {
            _frames = frames;
            _mass = mass;
        }

        public bool IsHeld(VehicleState vehicle) =>
            vehicle.Situation == Situation.Prelaunch || vehicle.Situation == Situation.Landed || vehicle.Situation == Situation.Splashed;

        public void Hold(VehicleState vehicle, in StepContext context)
        {
            BodyId body = vehicle.ReferenceBody;
            // The step-start pose; the reference point uses the centre of mass that state was built on.
            Vector3d startReference = vehicle.ReferencePositionFor(_mass.AsBuilt(vehicle));
            vehicle.PreviousReferencePosition = startReference;
            vehicle.PreviousAttitude = vehicle.Attitude;
            SurfaceAnchor anchor = vehicle.SurfaceAnchor;
            if (!anchor.IsSet)
            {
                QuaternionD toBodyFixed = _frames.BodyFixedToInertial(body, context.Time).Inverse;
                anchor = new SurfaceAnchor(toBodyFixed.Rotate(startReference), (toBodyFixed * vehicle.Attitude).Normalized);
                vehicle.SurfaceAnchor = anchor;
            }

            QuaternionD toInertial = _frames.BodyFixedToInertial(body, context.Time + context.DeltaTime);
            QuaternionD attitude = (toInertial * anchor.BodyFixedAttitude).Normalized;
            Vector3d reference = toInertial.Rotate(anchor.BodyFixedReferencePosition);
            // The state is rebuilt on the current centre of mass: recorded as built.
            Vector3d centreOfMass = _mass.Record(vehicle).CentreOfMass;

            vehicle.Attitude = attitude;
            vehicle.Position = reference + attitude.Rotate(centreOfMass);
            vehicle.Velocity = _frames.RotationVelocityAt(body, vehicle.Position);
            vehicle.AngularVelocity = attitude.Inverse.Rotate(_frames.AngularVelocity(body));
        }
    }
}
