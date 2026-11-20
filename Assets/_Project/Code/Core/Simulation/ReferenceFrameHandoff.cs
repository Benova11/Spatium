using Spatium.Core.Bodies;
using Spatium.Core.Gravity;
using Spatium.Core.Math;
using Spatium.Core.Orbits;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Simulation
{
    /// <summary>
    /// The reference <see cref="IReferenceFrameHandoff"/>, entirely through <see cref="IGravityModel"/> (it never knows which
    /// model runs). A change shifts <see cref="VehicleState.PreviousReferencePosition"/> by the same frame offset so render
    /// interpolation stays continuous.
    /// </summary>
    public sealed class ReferenceFrameHandoff : IReferenceFrameHandoff
    {
        // A coast crosses at most a handful of regions; the bound only guards against a model that keeps reporting changes.
        const int MaxChangesPerCoast = 8;

        readonly IGravityModel _gravity;
        readonly ISimulationEventSink _events;

        public ReferenceFrameHandoff(IGravityModel gravity, ISimulationEventSink events)
        {
            _gravity = gravity;
            _events = events;
        }

        public void Update(VehicleState vehicle, double time)
        {
            if (_gravity.TryFindReferenceChange(vehicle.ReferenceBody, vehicle.State, time, 0.0, out ReferenceChange change))
            {
                Apply(vehicle, vehicle.State, in change);
            }
        }

        public void Coast(VehicleState vehicle, double time, double dt)
        {
            double end = time + dt;
            double t = time;
            for (int i = 0; i < MaxChangesPerCoast; i++)
            {
                double remaining = end - t;
                if (!_gravity.TryFindReferenceChange(vehicle.ReferenceBody, vehicle.State, t, remaining, out ReferenceChange change))
                {
                    break;
                }

                double step = change.Time - t;
                StateVector before = _gravity.Coast(vehicle.ReferenceBody, vehicle.State, t, step);
                Turn(vehicle, step);
                Apply(vehicle, before, in change);
                t = change.Time;
            }

            double rest = end - t;
            if (rest > 0)
            {
                StateVector after = _gravity.Coast(vehicle.ReferenceBody, vehicle.State, t, rest);
                vehicle.Position = after.Position;
                vehicle.Velocity = after.Velocity;
                Turn(vehicle, rest);
            }
        }

        void Apply(VehicleState vehicle, StateVector oldFrameState, in ReferenceChange change)
        {
            BodyId from = vehicle.ReferenceBody;
            Vector3d shift = change.StateInNewFrame.Position - oldFrameState.Position;
            vehicle.ReferenceBody = change.NewBody;
            vehicle.Position = change.StateInNewFrame.Position;
            vehicle.Velocity = change.StateInNewFrame.Velocity;
            vehicle.PreviousReferencePosition += shift;
            _events.Publish(new ReferenceBodyChanged(change.Time, vehicle.Id, from, change.NewBody));
        }

        /// <summary>Kinematic rotation at the constant body-frame rate (identity when at rest, so the attitude is untouched).</summary>
        static void Turn(VehicleState vehicle, double dt)
        {
            Vector3d omega = vehicle.AngularVelocity;
            if (omega.SqrMagnitude > 0 && dt != 0)
            {
                vehicle.Attitude = (vehicle.Attitude * QuaternionD.FromRotationVector(omega * dt)).Normalized;
            }
        }
    }
}
