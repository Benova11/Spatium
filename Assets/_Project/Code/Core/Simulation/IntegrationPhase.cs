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
    /// <para>Rotation: <see cref="RigidBodyRotation.Step"/> (Euler's equations by RK4, rotation-vector attitude update) with
    /// the end-of-step inertia tensor and the torque held over the step.</para>
    /// <para>The proper acceleration, held over the step, is also accumulated into <see cref="VehicleState.SensedDeltaV"/>
    /// (what the vehicle's accelerometers sense).</para>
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

                if (_hold.IsHeld(vehicle))
                {
                    _hold.Hold(vehicle, in context);
                    vehicle.ProperAcceleration = Vector3d.Zero;
                    forces.Clear();
                    continue;
                }

                // The step-start reference point uses the centre of mass the state was built on (propulsion only
                // invalidated the cache).
                vehicle.PreviousReferencePosition = vehicle.ReferencePositionFor(_mass.AsBuilt(vehicle));
                vehicle.PreviousAttitude = vehicle.Attitude;
                MassProperties massProperties = _mass.Get(vehicle);

                double meanMass = massProperties.Mass + 0.5 * forces.MassExpelled;
                Vector3d properAcceleration = forces.Force / meanMass;
                Translate(vehicle, properAcceleration, in context);
                Rotate(vehicle, massProperties.Inertia, forces.Torque, context.DeltaTime);
                vehicle.ProperAcceleration = properAcceleration;
                vehicle.SensedDeltaV += properAcceleration * context.DeltaTime;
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
            QuaternionD attitude = vehicle.Attitude;
            Vector3d omega = vehicle.AngularVelocity;
            RigidBodyRotation.Step(ref attitude, ref omega, in inertia, inertia.Inverse, torque, h);
            vehicle.Attitude = attitude;
            vehicle.AngularVelocity = omega;
        }
    }
}
