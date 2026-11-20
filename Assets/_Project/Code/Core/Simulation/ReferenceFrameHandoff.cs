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

        /// <summary>Largest rotation per torque-free sub-step, rad (RK4 error per sub-step ~ (ω h)⁵).</summary>
        const double MaxTurnPerSubstep = 0.05;

        /// <summary>Sub-step budget per turn (a fast tumble over a long jump takes larger, still stable, sub-steps).</summary>
        const int MaxSubsteps = 20000;

        readonly IGravityModel _gravity;
        readonly IMassProperties _mass;
        readonly ISimulationEventSink _events;

        public ReferenceFrameHandoff(IGravityModel gravity, IMassProperties mass, ISimulationEventSink events)
        {
            _gravity = gravity;
            _mass = mass;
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
            vehicle.PreviousReferencePosition = vehicle.ReferencePositionFor(_mass.AsBuilt(vehicle));
            vehicle.PreviousAttitude = vehicle.Attitude;
            CoastAnchor anchor = vehicle.CoastAnchor;
            if (!anchor.Continues(vehicle.ReferenceBody, vehicle.Position, vehicle.Velocity, time))
            {
                anchor.Anchor(vehicle.ReferenceBody, vehicle.State, time);
            }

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
                StateVector before = _gravity.Coast(vehicle.ReferenceBody, anchor.State, anchor.Epoch, change.Time - anchor.Epoch);
                Turn(vehicle, step);
                Apply(vehicle, before, in change);
                anchor.Anchor(vehicle.ReferenceBody, vehicle.State, change.Time);
                t = change.Time;
            }

            double rest = end - t;
            if (rest > 0)
            {
                // From the anchor, not from the last step's result: no per-step re-derivation of the conic (the ×1 drift).
                StateVector after = _gravity.Coast(vehicle.ReferenceBody, anchor.State, anchor.Epoch, end - anchor.Epoch);
                vehicle.Position = after.Position;
                vehicle.Velocity = after.Velocity;
                Turn(vehicle, rest);
            }

            anchor.Left(vehicle.Position, vehicle.Velocity, end);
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

        /// <summary>
        /// Torque-free rotation over <paramref name="dt"/> (the rails attitude rule, <see cref="IRailsHandoff"/>): Euler's
        /// equations with zero torque in sub-steps of at most <see cref="MaxTurnPerSubstep"/> rad of rotation (at most
        /// <see cref="MaxSubsteps"/> of them), so angular momentum is kept for any body, not only a principal-axis spin.
        /// A vehicle at rest is untouched.
        /// </summary>
        void Turn(VehicleState vehicle, double dt)
        {
            Vector3d omega = vehicle.AngularVelocity;
            if (!(omega.SqrMagnitude > 0) || dt == 0)
            {
                return;
            }

            Matrix3d inertia = _mass.Get(vehicle).Inertia;
            Matrix3d inverse = inertia.Inverse;
            double turn = omega.Magnitude * System.Math.Abs(dt);
            int substeps = (int)System.Math.Min(MaxSubsteps, System.Math.Max(1.0, System.Math.Ceiling(turn / MaxTurnPerSubstep)));
            double h = dt / substeps;
            QuaternionD attitude = vehicle.Attitude;
            for (int i = 0; i < substeps; i++)
            {
                RigidBodyRotation.Step(ref attitude, ref omega, in inertia, in inverse, Vector3d.Zero, h);
            }

            vehicle.Attitude = attitude;
            vehicle.AngularVelocity = omega;
        }
    }
}
