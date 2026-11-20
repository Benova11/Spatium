using Spatium.Core.Gravity;
using Spatium.Core.Math;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Simulation
{
    /// <summary>
    /// Advances each free vehicle's rigid-body state over the step (spec §4) and clears its force accumulator.
    /// <para>Translation: classic RK4. Gravity is re-evaluated at each sub-stage through <see cref="IGravityModel"/> (the
    /// first stage reuses the Gravity phase's sample); the non-gravitational force is held over the step and divided by
    /// the step's mean mass (propulsion has already drawn the step's propellant, so mean = end mass + half the mass
    /// expelled — for a constant-thrust burn this matches the rocket equation to O((ṁ·dt/m)²) per step).</para>
    /// <para>Rotation: Euler's equations ω̇ = I⁻¹(τ − ω × Iω) in the vehicle frame by RK4, with the end-of-step inertia
    /// tensor and the torque held over the step; attitude by the rotation-vector exponential of the step's rotation
    /// (Simpson's rule over ω plus the second-order Magnus correction), then renormalised.</para>
    /// Held vehicles (<see cref="IVehicleHold"/>) are moved by the hold instead; on-rails (<see cref="Situation.Coasting"/>)
    /// and destroyed vehicles are skipped.
    /// </summary>
    public sealed class IntegrationPhase : ISimulationPhase
    {
        readonly IGravityModel _gravity;
        readonly IMassProperties _mass;
        readonly IVehicleHold _hold;

        public IntegrationPhase(IGravityModel gravity, IMassProperties mass, IVehicleHold hold)
        {
            _gravity = gravity;
            _mass = mass;
            _hold = hold;
        }

        public double MaxStep => double.PositiveInfinity;

        public void Step(UniverseState universe, in StepContext context)
        {
            for (int i = 0; i < universe.Vehicles.Count; i++)
            {
                VehicleState vehicle = universe.Vehicles[i];
                ForceAccumulator forces = vehicle.Forces;
                if (vehicle.Situation == Situation.Destroyed || vehicle.Situation == Situation.Coasting)
                {
                    // Destroyed vehicles keep their last state; coasting ones are moved by the Coast phase.
                    forces.Clear();
                    continue;
                }

                // The cached centre of mass is still the step-start one here (propulsion only invalidated it), so the
                // hold sees the reference point consistent with the state.
                vehicle.PreviousReferencePosition = vehicle.ReferencePosition;
                vehicle.PreviousAttitude = vehicle.Attitude;
                if (_hold.IsHeld(vehicle))
                {
                    _hold.Hold(vehicle, in context);
                    vehicle.ProperAcceleration = Vector3d.Zero;
                    forces.Clear();
                    continue;
                }

                MassProperties massProperties = _mass.Get(vehicle);

                double meanMass = massProperties.Mass + 0.5 * forces.MassExpelled;
                Vector3d properAcceleration = forces.Force / meanMass;
                Translate(vehicle, properAcceleration, in context);
                Rotate(vehicle, massProperties.Inertia, forces.Torque, context.DeltaTime);
                vehicle.ProperAcceleration = properAcceleration;
                forces.Clear();
            }
        }

        void Translate(VehicleState vehicle, Vector3d properAcceleration, in StepContext context)
        {
            double h = context.DeltaTime;
            double t = context.Time;
            Vector3d r0 = vehicle.Position;
            Vector3d v0 = vehicle.Velocity;

            Vector3d a1 = vehicle.Forces.GravityAcceleration + properAcceleration;
            Vector3d r2 = r0 + v0 * (0.5 * h);
            Vector3d v2 = v0 + a1 * (0.5 * h);
            Vector3d a2 = _gravity.AccelerationAt(vehicle.ReferenceBody, r2, t + 0.5 * h) + properAcceleration;
            Vector3d r3 = r0 + v2 * (0.5 * h);
            Vector3d v3 = v0 + a2 * (0.5 * h);
            Vector3d a3 = _gravity.AccelerationAt(vehicle.ReferenceBody, r3, t + 0.5 * h) + properAcceleration;
            Vector3d r4 = r0 + v3 * h;
            Vector3d v4 = v0 + a3 * h;
            Vector3d a4 = _gravity.AccelerationAt(vehicle.ReferenceBody, r4, t + h) + properAcceleration;

            vehicle.Position = r0 + (v0 + (v2 + v3) * 2.0 + v4) * (h / 6.0);
            vehicle.Velocity = v0 + (a1 + (a2 + a3) * 2.0 + a4) * (h / 6.0);
        }

        static void Rotate(VehicleState vehicle, Matrix3d inertia, Vector3d torque, double h)
        {
            Matrix3d inverse = inertia.Inverse;
            Vector3d w0 = vehicle.AngularVelocity;
            Vector3d d1 = AngularAcceleration(inertia, inverse, torque, w0);
            Vector3d d2 = AngularAcceleration(inertia, inverse, torque, w0 + d1 * (0.5 * h));
            Vector3d d3 = AngularAcceleration(inertia, inverse, torque, w0 + d2 * (0.5 * h));
            Vector3d d4 = AngularAcceleration(inertia, inverse, torque, w0 + d3 * h);
            Vector3d w1 = w0 + (d1 + (d2 + d3) * 2.0 + d4) * (h / 6.0);

            // ω at mid-step by cubic Hermite interpolation, ∫ω by Simpson, plus the Magnus commutator term for
            // body-frame (right-multiplied) rotation.
            Vector3d wMid = (w0 + w1) * 0.5 + (d1 - d4) * (h / 8.0);
            Vector3d rotation = (w0 + wMid * 4.0 + w1) * (h / 6.0) + Vector3d.Cross(w0, w1) * (h * h / 12.0);

            vehicle.Attitude = (vehicle.Attitude * QuaternionD.FromRotationVector(rotation)).Normalized;
            vehicle.AngularVelocity = w1;
        }

        static Vector3d AngularAcceleration(Matrix3d inertia, Matrix3d inverse, Vector3d torque, Vector3d w) =>
            inverse * (torque - Vector3d.Cross(w, inertia * w));
    }
}
