using NUnit.Framework;
using Spatium.Core.Aerodynamics;
using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Orbits;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Core.Aerodynamics
{
    /// <summary>
    /// The per-part reference-area model against hand-computed results: drag F = q·C_d·A, terminal velocity m·g = q·C_d·A,
    /// stack shadowing (disc + annulus, reversed when flying tail-first), the cross-flow normal force and the sign of the
    /// aerodynamic torque, an orbit decaying inside the atmosphere and nothing at all above it. Air values at 10 km from
    /// the 1976 table (ρ = 0.41351 kg/m³).
    /// </summary>
    public sealed class AerodynamicsTests
    {
        const double Density10Km = 0.41351;
        const double Degree = MathD.DegreesToRadians;

        static VehicleState SpawnAbovePole(TestSimulation sim, VehicleBlueprint blueprint, double altitude, Vector3d airVelocity, QuaternionD attitude)
        {
            // Over the pole the co-rotating air is still (ω × r = 0), so the inertial velocity is the air-relative one.
            Vector3d r = TestBodies.EarthPole * (TestBodies.EarthRadius + altitude);
            return sim.Factory.Create(blueprint, new VehiclePlacement(TestBodies.Earth,
                new StateVector(r, sim.Frames.RotationVelocityAt(TestBodies.Earth, r) + airVelocity), attitude, Vector3d.Zero, Situation.Flying));
        }

        static void StepAero(TestSimulation sim) => sim.Aerodynamics.Step(sim.Universe, new StepContext(sim.Universe.Time, sim.Settings.FixedStep, sim.Universe.StepCount));

        [Test]
        public void A_plate_flying_face_on_feels_q_Cd_A()
        {
            TestSimulation sim = TestSimulation.Earth();
            var velocity = new Vector3d(0, 0, 250);
            VehicleState plate = SpawnAbovePole(sim, TestParts.DragPlate(), 10000, velocity, QuaternionD.Identity);
            StepAero(sim);

            double expected = 0.5 * Density10Km * 250 * 250 * TestParts.DragPlateCd * System.Math.PI * TestParts.DragPlateRadius * TestParts.DragPlateRadius;
            Vector3d force = plate.Forces.Force;
            Assert.That(force.Magnitude, Is.EqualTo(expected).Within(0.5).Percent);
            Assert.That(Vector3d.Dot(force.Normalized, velocity.Normalized), Is.EqualTo(-1).Within(1e-12), "against the air-relative velocity");
            Assert.That(plate.Forces.Parts.Count, Is.EqualTo(1));
            Assert.That(plate.Forces.Parts[0].Source, Is.EqualTo(PartForceSource.Aerodynamic));
        }

        [Test]
        public void A_falling_plate_settles_at_its_terminal_velocity()
        {
            TestSimulation sim = TestSimulation.Earth();
            VehicleState plate = SpawnAbovePole(sim, TestParts.DragPlate(), 3000, Vector3d.Zero, QuaternionD.LookRotation(TestBodies.EarthPole, Vector3d.UnitX));
            sim.Steps(2000);

            FlightConditions air = sim.Conditions.For(plate.ReferenceBody, plate.Position, plate.Velocity, plate.Attitude);
            double g = plate.Forces.GravityAcceleration.Magnitude;
            double area = System.Math.PI * TestParts.DragPlateRadius * TestParts.DragPlateRadius;
            double terminal = System.Math.Sqrt(2 * TestParts.DragPlateMass * g / (air.Air.Density * TestParts.DragPlateCd * area));
            TestContext.WriteLine($"at {air.Altitude:F0} m: {air.AirSpeed:F3} m/s, terminal {terminal:F3} m/s");
            Assert.That(air.Altitude, Is.GreaterThan(500), "still falling");
            Assert.That(air.AirSpeed, Is.EqualTo(terminal).Within(1).Percent);
        }

        [Test]
        public void A_nose_ahead_of_a_wider_body_exposes_its_disc_and_the_annulus_and_the_engine_in_the_wake_nothing()
        {
            TestSimulation sim = TestSimulation.FreeSpace();
            var blueprint = new VehicleBlueprint("Stack", new[]
            {
                TestParts.Root(0, "cyl-a"),
                TestParts.Below(1, "cyl-b", 0, -3.0),
                TestParts.Below(2, "engine-s2", 1, -6.0),
            }, new BlueprintStage[0]);
            VehicleState stack = sim.SpawnFlying(blueprint);
            var exposure = new PartExposure[3];
            sim.Shadowing.Compute(stack, exposure);

            double pi = System.Math.PI;
            // Flying nose-first the upper faces are windward: the nose's disc, the body's annulus, nothing of the engine.
            Assert.That(exposure[0].UpperArea, Is.EqualTo(pi * 1.0).Within(1e-9));
            Assert.That(exposure[1].UpperArea, Is.EqualTo(pi * (1.5 * 1.5 - 1.0)).Within(1e-9));
            Assert.That(exposure[2].UpperArea, Is.EqualTo(0).Within(1e-9));
            // Tail-first the lower faces are: the engine's disc, the body's annulus around it, nothing of the nose.
            Assert.That(exposure[2].LowerArea, Is.EqualTo(pi * 0.8 * 0.8).Within(1e-9));
            Assert.That(exposure[1].LowerArea, Is.EqualTo(pi * (1.5 * 1.5 - 0.8 * 0.8)).Within(1e-9));
            Assert.That(exposure[0].LowerArea, Is.EqualTo(0).Within(1e-9));
            Assert.That(exposure[2].SideLength, Is.EqualTo(2.0).Within(1e-9), "the engine's side is in the air");
        }

        [Test]
        public void A_payload_inside_its_fairing_has_no_side_in_the_air()
        {
            TestSimulation sim = TestSimulation.FreeSpace();
            VehicleState lv1 = sim.SpawnFlying(TestVehicles.Lv1());
            var exposure = new PartExposure[lv1.Parts.Count];
            sim.Shadowing.Compute(lv1, exposure);
            int payload = lv1.IndexOfPart(TestVehicles.Lv1PayloadId), fairing = lv1.IndexOfPart(TestVehicles.Lv1Fairing);
            Assert.That(exposure[payload].SideLength, Is.EqualTo(0));
            Assert.That(exposure[payload].UpperArea, Is.EqualTo(0));
            Assert.That(exposure[fairing].UpperArea, Is.EqualTo(System.Math.PI * 1.85 * 1.85).Within(1e-9), "the fairing's nose takes the flow");
        }

        /// <summary>
        /// Two identical slabs (r 0.5, L 4) at 5° angle of attack: two normal forces, both against the cross-flow — the
        /// cross-flow term −½ρ·C_n·(2rL)·|v⊥|·v⊥ over both sides, acting mid-stack (z = −2), and the slender-body term
        /// −ρ·|v_z|·πr²·v⊥ on the nose's exposed disc, at the flat nose face (z = +2). The torque turns the nose toward the
        /// flow (restoring) only if their centre of pressure is behind the centre of mass; with the nose force this
        /// flat-nosed stack overturns either way round (a bare rocket flies on its gimbals).
        /// </summary>
        [TestCase("slab-heavy", "slab-light")]
        [TestCase("slab-light", "slab-heavy")]
        public void Normal_force_opposes_the_cross_flow_and_the_torque_follows_the_centre_of_pressure(string upper, string lower)
        {
            TestSimulation sim = TestSimulation.Earth();
            double speed = 200, alpha = 5 * Degree;
            var velocity = new Vector3d(0, speed * System.Math.Sin(alpha), speed * System.Math.Cos(alpha));
            VehicleState stack = SpawnAbovePole(sim, TestParts.Slabs(upper, lower), 10000, velocity, QuaternionD.Identity);
            StepAero(sim);

            double crossFlow = speed * System.Math.Sin(alpha);
            double crossTerm = 0.5 * Density10Km * AeroCoefficients.DefaultNormalForce * (2 * 0.5 * 4.0 * 2) * crossFlow * crossFlow;
            double noseTerm = Density10Km * speed * System.Math.Cos(alpha) * System.Math.PI * 0.25 * crossFlow;
            Vector3d force = stack.Forces.Force;
            Assert.That(force.Y, Is.EqualTo(-(crossTerm + noseTerm)).Within(0.5).Percent, "normal force against the cross-flow");

            double centreOfPressure = (noseTerm * 2.0 - crossTerm * 2.0) / (noseTerm + crossTerm);
            bool restoring = centreOfPressure < sim.Mass.Get(stack).CentreOfMass.Z;
            Vector3d torque = stack.Forces.Torque;
            double sense = Vector3d.Dot(torque, Vector3d.Cross(Vector3d.UnitZ, velocity));
            Assert.That(sense > 0, Is.EqualTo(restoring), restoring ? "restoring" : "overturning");
        }

        [Test]
        public void A_130_km_orbit_loses_energy_every_step_and_nothing_acts_above_140_km()
        {
            TestSimulation sim = TestSimulation.Earth();
            VehicleState low = Circular(sim, 130000, Vector3d.UnitX);
            VehicleState high = Circular(sim, 150000, -Vector3d.UnitX);
            double start = Energy(low);
            double previous = start;
            double highEnergy = Energy(high);
            for (int i = 0; i < 20000; i++)
            {
                sim.Steps(1);
                double energy = Energy(low);
                Assert.That(energy, Is.LessThan(previous), $"step {i}: the air takes energy every step");
                previous = energy;
            }

            Assert.That(low.Situation, Is.EqualTo(Situation.Flying), "integrated in the air");
            Assert.That(high.Situation, Is.EqualTo(Situation.Coasting), "on rails above it");
            Assert.That(Energy(high), Is.EqualTo(highEnergy).Within(1e-7).Percent, "no drag above 140 km (Kepler round-off only)");

            // Off rails just above the top, the phase adds nothing at all.
            VehicleState above = Circular(sim, 140001, Vector3d.UnitY);
            sim.KeepOffRails(above);
            sim.Steps(1);
            Assert.That(above.Situation, Is.EqualTo(Situation.Flying));
            StepAero(sim);
            Assert.That(above.Forces.Force, Is.EqualTo(Vector3d.Zero));
            Assert.That(above.Forces.Parts.StepIndex, Is.EqualTo(-1), "no aerodynamic record ever");
            TestContext.WriteLine($"130 km: specific orbital energy fell {start - previous:F1} J/kg in 400 s");
        }

        static VehicleState Circular(TestSimulation sim, double altitude, Vector3d along)
        {
            double r = TestBodies.EarthRadius + altitude;
            Vector3d position = Vector3d.Cross(along, Vector3d.UnitZ).Normalized * r;
            return sim.Spawn(TestParts.PodOnly(), position, along * System.Math.Sqrt(TestBodies.EarthMu / r), QuaternionD.Identity, Situation.Flying);
        }

        static double Energy(VehicleState vehicle) => 0.5 * vehicle.Velocity.SqrMagnitude - TestBodies.EarthMu / vehicle.Position.Magnitude;
    }
}
