using NUnit.Framework;
using Spatium.Core.Math;
using Spatium.Core.Orbits;
using Spatium.Core.Propulsion;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Core.Vehicles
{
    /// <summary>
    /// Draining propellant moves the centre of mass through the vehicle; the state point follows it with the rigid body's
    /// motion (<see cref="IStatePointRecentring"/>). One propulsion step is taken on its own (forces accumulate, nothing is
    /// integrated), so the structure's every material point must be exactly where, and moving exactly as, it was.
    /// </summary>
    public sealed class StatePointRecentringTests
    {
        /// <summary>A long step, so the drain moves the centre of mass by metres rather than millimetres.</summary>
        const double DrainStep = 20.0;

        static VehicleState Burning(TestSimulation sim, Vector3d angularVelocity)
        {
            VehicleState vehicle = sim.Factory.Create(TestParts.SingleStage(), new VehiclePlacement(
                TestSimulation.Body,
                new StateVector(new Vector3d(12, -5, 3), new Vector3d(40, 7, -3)),
                QuaternionD.AxisAngle(new Vector3d(1, 2, 3), 0.7),
                angularVelocity,
                Situation.Flying));
            var engine = (EngineModuleState)vehicle.Parts[vehicle.IndexOfPart(TestParts.EngineS2)].Modules[0];
            engine.Ignited = true;
            engine.Ignitions = 1;
            engine.Throttle = 1;
            vehicle.Commands.Throttle = 1;
            return vehicle;
        }

        static void Drain(TestSimulation sim)
        {
            new PropulsionPhase(sim.Parts, sim.Mass, sim.Topology, sim.Propellant, new VacuumAmbient(), sim.Events, sim.Recentring)
                .Step(sim.Universe, new StepContext(0, DrainStep, sim.Universe.StepCount));
        }

        static Vector3d WorldPosition(TestSimulation sim, VehicleState vehicle, Vector3d bodyPoint) =>
            vehicle.ReferencePositionFor(sim.Mass.Get(vehicle)) + vehicle.Attitude.Rotate(bodyPoint);

        /// <summary>The rigid body's velocity at a vehicle-frame point: v + R(ω × (p − c)).</summary>
        static Vector3d WorldVelocity(TestSimulation sim, VehicleState vehicle, Vector3d bodyPoint) =>
            vehicle.Velocity + vehicle.Attitude.Rotate(Vector3d.Cross(vehicle.AngularVelocity, bodyPoint - sim.Mass.Get(vehicle).CentreOfMass));

        [Test]
        public void A_draining_vehicle_that_is_not_turning_keeps_every_part_where_it_is()
        {
            TestSimulation sim = TestSimulation.FreeSpace();
            VehicleState vehicle = Burning(sim, Vector3d.Zero);
            Vector3d c0 = sim.Mass.Get(vehicle).CentreOfMass;
            var before = new Vector3d[vehicle.Parts.Count];
            for (int i = 0; i < before.Length; i++)
            {
                before[i] = WorldPosition(sim, vehicle, vehicle.Parts[i].Position);
            }

            Drain(sim);

            Assert.That((sim.Mass.Get(vehicle).CentreOfMass - c0).Magnitude, Is.GreaterThan(0.1), "the drain moved the centre of mass");
            for (int i = 0; i < before.Length; i++)
            {
                Vector3d after = WorldPosition(sim, vehicle, vehicle.Parts[i].Position);
                Assert.That((after - before[i]).Magnitude, Is.LessThan(1e-9), $"part {vehicle.Parts[i].InstanceId} moved");
            }
        }

        [Test]
        public void A_draining_vehicle_that_is_turning_takes_no_impulse()
        {
            TestSimulation sim = TestSimulation.FreeSpace();
            var omega = new Vector3d(0.3, 0, 0);
            VehicleState vehicle = Burning(sim, omega);
            MassProperties whole = sim.Mass.Get(vehicle);
            int n = vehicle.Parts.Count;
            var velocity = new Vector3d[n];
            var partMass = new double[n];
            var partCentre = new Vector3d[n];
            for (int i = 0; i < n; i++)
            {
                velocity[i] = WorldVelocity(sim, vehicle, vehicle.Parts[i].Position);
                PartMass mass = sim.Mass.PartMass(vehicle, i);
                partMass[i] = mass.Mass;
                partCentre[i] = mass.CentreOfMass;
            }

            Vector3d momentumBefore = vehicle.Velocity * whole.Mass;
            Vector3d v0 = vehicle.Velocity;
            Drain(sim);

            MassProperties drained = sim.Mass.Get(vehicle);
            Vector3d shift = drained.CentreOfMass - whole.CentreOfMass;
            Assert.That(System.Math.Abs(shift.Z) / shift.Magnitude, Is.GreaterThan(0.999), "the stack drains along its axis (z)");
            Assert.That(Vector3d.Cross(omega, shift).Magnitude, Is.GreaterThan(0.01), "a fixed state velocity would have jumped by |ω × Δc|");
            Assert.That(vehicle.AngularVelocity, Is.EqualTo(omega), "the rigid body's spin is untouched");

            for (int i = 0; i < n; i++)
            {
                Vector3d after = WorldVelocity(sim, vehicle, vehicle.Parts[i].Position);
                Assert.That((after - velocity[i]).Magnitude, Is.LessThan(1e-9), $"part {vehicle.Parts[i].InstanceId}'s velocity jumped");
            }

            // What left carried the rigid body's velocity at the point it left from (its mass-weighted centre, part by part):
            // the remaining structure's momentum changes by exactly that and nothing else.
            double expelled = 0;
            Vector3d expelledMoment = Vector3d.Zero;
            for (int i = 0; i < n; i++)
            {
                PartMass mass = sim.Mass.PartMass(vehicle, i);
                expelled += partMass[i] - mass.Mass;
                expelledMoment += partCentre[i] * partMass[i] - mass.CentreOfMass * mass.Mass;
            }

            Vector3d expelledVelocity = v0 + vehicle.Attitude.Rotate(Vector3d.Cross(omega, expelledMoment / expelled - whole.CentreOfMass));
            Vector3d momentumAfter = vehicle.Velocity * drained.Mass;
            Vector3d expected = momentumBefore - expelledVelocity * expelled;
            Assert.That(expelled, Is.EqualTo(whole.Mass - drained.Mass).Within(1e-9).Percent);
            Assert.That((momentumAfter - expected).Magnitude / momentumBefore.Magnitude, Is.LessThan(1e-12),
                $"remaining momentum {momentumAfter} vs before − expelled {expected}");
        }
    }
}
