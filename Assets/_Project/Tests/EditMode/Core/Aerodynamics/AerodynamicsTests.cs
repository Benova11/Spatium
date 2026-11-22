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
            // (The keep-off-rails roll's couple is recorded on the pod since S5 T2; no record is the air's.)
            for (int k = 0; k < above.Forces.Parts.Count; k++)
            {
                Assert.That(above.Forces.Parts[k].Source, Is.Not.EqualTo(PartForceSource.Aerodynamic), "no aerodynamic record ever");
            }
            TestContext.WriteLine($"130 km: specific orbital energy fell {start - previous:F1} J/kg in 400 s");
        }

        /// <summary>How a part leaves the stack in the exposure-cache tests.</summary>
        public enum PartSetChange
        {
            StructuralBreak,
            Separation,
        }

        /// <summary>
        /// Cylinder A (r 1) stands on cylinder B (r 1.5, the root, which keeps the vehicle): flying nose-first at 10 km and
        /// 250 m/s the stack's exposure is cached; A then leaves (a break, or a separation as a jettison does). The remaining
        /// vehicle's axial force is that of a freshly spawned cylinder B in the same state, and — B's whole top disc now in the
        /// air — the analytic q·(C_d,top·πR² + C_d,base·πR² + C_f·2πR·L): the cache did not keep A's shadow.
        /// </summary>
        [TestCase(PartSetChange.StructuralBreak)]
        [TestCase(PartSetChange.Separation)]
        public void After_a_part_leaves_the_exposure_is_that_of_a_fresh_vehicle_with_the_newly_exposed_face_in_the_air(PartSetChange change)
        {
            TestSimulation sim = TestSimulation.Earth();
            var stack = new VehicleBlueprint("B under A", new[]
            {
                TestParts.Root(0, "cyl-b"),
                new PartPlacement(1, "cyl-a", 0, "bottom", "top", new Vector3d(0, 0, 3.0), QuaternionD.Identity),
            }, new BlueprintStage[0]);
            VehicleState vehicle = SpawnAbovePole(sim, stack, 10000, new Vector3d(0, 0, 250), QuaternionD.Identity);
            StepAero(sim, 1);
            Assert.That(vehicle.Exposure.Valid, Is.True, "cached");
            Assert.That(vehicle.Exposure.Parts[0].UpperArea, Is.EqualTo(System.Math.PI * (1.5 * 1.5 - 1.0)).Within(1e-9), "B's annulus only");

            if (change == PartSetChange.StructuralBreak) sim.Separation.Break(sim.Universe, vehicle, 1);
            else sim.Separation.Separate(sim.Universe, vehicle, 1, 0);
            Assert.That(vehicle.Parts.Count == 1 && vehicle.Parts[0].InstanceId == 0, Is.True, "B keeps the vehicle");

            VehicleState fresh = SpawnAbovePole(sim, new VehicleBlueprint("B", new[] { TestParts.Root(0, "cyl-b") }, new BlueprintStage[0]),
                10000, new Vector3d(0, 0, 250), QuaternionD.Identity);
            fresh.Position = vehicle.Position;
            fresh.Velocity = vehicle.Velocity;
            fresh.Attitude = vehicle.Attitude;
            fresh.AngularVelocity = vehicle.AngularVelocity;
            StepAero(sim, 2);

            FlightConditions air = sim.Conditions.For(vehicle.ReferenceBody, vehicle.Position, vehicle.Velocity, vehicle.Attitude);
            AeroCoefficients aero = sim.Parts.Get("cyl-b").Aero;
            double r = 1.5, area = System.Math.PI * r * r;
            double expected = -air.DynamicPressure * (aero.Top.FaceDrag.At(air.Mach) * area + aero.BaseDrag.At(air.Mach) * area
                                                      + aero.SkinFrictionAt(air.Mach) * 2 * System.Math.PI * r * 4.0);
            Assert.That(AxialForce(vehicle), Is.EqualTo(AxialForce(fresh)).Within(1e-12).Percent, "the same as a fresh vehicle");
            Assert.That(AxialForce(vehicle), Is.EqualTo(expected).Within(1e-9).Percent, "B's whole top disc in the air");
        }

        /// <summary>
        /// LV-1 at 10 km, 250 m/s nose-first: once the fairing goes (as staging separates it), the stack left is exposed as a
        /// freshly spawned LV-1 without a fairing — the payload's top disc πr² newly in the air — and feels the same axial force.
        /// </summary>
        [Test]
        public void After_the_fairing_jettisons_the_stack_is_exposed_as_a_fresh_one_without_it()
        {
            TestSimulation sim = TestSimulation.Earth();
            VehicleState vehicle = SpawnAbovePole(sim, TestVehicles.Lv1(), 10000, new Vector3d(0, 0, 250), QuaternionD.Identity);
            int payload = vehicle.IndexOfPart(TestVehicles.Lv1PayloadId);
            StepAero(sim, 1);
            Assert.That(vehicle.Exposure.Parts[payload].UpperArea, Is.EqualTo(0), "enclosed");

            VehicleState debris = sim.Separation.Separate(sim.Universe, vehicle, TestVehicles.Lv1Fairing, 0);
            VehicleState stack = vehicle.IndexOfPart(TestVehicles.Lv1PayloadId) >= 0 ? vehicle : debris;
            Assert.That(stack.IndexOfPart(TestVehicles.Lv1Fairing), Is.LessThan(0));

            VehicleBlueprint lv1 = TestVehicles.Lv1();
            var parts = new System.Collections.Generic.List<PartPlacement>();
            foreach (PartPlacement placement in lv1.Parts)
            {
                if (placement.InstanceId != TestVehicles.Lv1Fairing)
                {
                    parts.Add(placement);
                }
            }

            VehicleState fresh = SpawnAbovePole(sim, new VehicleBlueprint("LV-1 without fairing", parts, new BlueprintStage[0]), 10000,
                new Vector3d(0, 0, 250), QuaternionD.Identity);
            fresh.Position = stack.Position;
            fresh.Velocity = stack.Velocity;
            fresh.Attitude = stack.Attitude;
            fresh.AngularVelocity = stack.AngularVelocity;
            StepAero(sim, 2);

            PartDefinition payloadPart = sim.Parts.Get(stack.Parts[stack.IndexOfPart(TestVehicles.Lv1PayloadId)].DefinitionId);
            double disc = System.Math.PI * payloadPart.Radius * payloadPart.Radius;
            Assert.That(stack.Exposure.Parts[stack.IndexOfPart(TestVehicles.Lv1PayloadId)].UpperArea, Is.EqualTo(disc).Within(1e-9),
                "the payload's top disc newly in the air");
            Assert.That(AxialForce(stack), Is.EqualTo(AxialForce(fresh)).Within(1e-12).Percent, "the same as a fresh vehicle");
        }

        /// <summary>
        /// A plume fills the base it streams past. Cylinder B (r 1.5) over cylinder A (r 1) over the upper tank (r 1) over its
        /// engine (r 0.8), nose-first at 10 km and 250 m/s: bases in the air are B's annulus π(1.5² − 1²), the tank's annulus
        /// π(1 − 0.8²) and the engine's disc π·0.8² (A's sits on the tank). With the engine firing, base drag is off on the
        /// engine and the tank it hangs from — each part's axial force rises by exactly q·C_d,base·A_base when it stops — and
        /// stays on for B, whose force is q·(C_d,top·πR² + C_d,base·π(R² − 1) + C_f·2πR·L) either way.
        /// </summary>
        [Test]
        public void A_firing_engine_fills_its_own_and_its_parents_base_and_no_other()
        {
            TestSimulation sim = TestSimulation.Earth();
            var stack = new VehicleBlueprint("Plume", new[]
            {
                TestParts.Root(0, "cyl-b"),
                TestParts.Below(1, "cyl-a", 0, -3.0),
                TestParts.Below(2, "tank-s2", 1, -6.0),
                TestParts.Below(3, "engine-s2", 2, -9.0),
            }, new BlueprintStage[0]);
            VehicleState vehicle = SpawnAbovePole(sim, stack, 10000, new Vector3d(0, 0, 250), QuaternionD.Identity);
            FlightConditions air = sim.Conditions.For(vehicle.ReferenceBody, vehicle.Position, vehicle.Velocity, vehicle.Attitude);
            double q = air.DynamicPressure, mach = air.Mach, pi = System.Math.PI;

            // Engine firing: its thrust (along +Z, with the flow) recorded as Propulsion records it, then the air.
            const long firing = 1, off = 2;
            int engine = vehicle.IndexOfPart(3);
            vehicle.Forces.Parts.Add(firing, new PartForceRecord(engine, 3, PartForceSource.Thrust, new Vector3d(0, 0, 1e5), vehicle.Parts[engine].Position));
            StepAero(sim, firing);
            double[] lit = { AxialForce(vehicle, 0), AxialForce(vehicle, 2), AxialForce(vehicle, 3) };
            StepAero(sim, off);
            double[] cold = { AxialForce(vehicle, 0), AxialForce(vehicle, 2), AxialForce(vehicle, 3) };

            double Base(string part, double area) => q * sim.Parts.Get(part).Aero.BaseDrag.At(mach) * area;
            Assert.That(lit[1] - cold[1], Is.EqualTo(Base("tank-s2", pi * (1 - 0.8 * 0.8))).Within(1e-9).Percent, "the parent's base: filled, then not");
            Assert.That(lit[2] - cold[2], Is.EqualTo(Base("engine-s2", pi * 0.8 * 0.8)).Within(1e-9).Percent, "the engine's base: filled, then not");

            AeroCoefficients b = sim.Parts.Get("cyl-b").Aero;
            double expected = -q * (b.Top.FaceDrag.At(mach) * pi * 1.5 * 1.5 + b.BaseDrag.At(mach) * pi * (1.5 * 1.5 - 1.0)
                                    + b.SkinFrictionAt(mach) * 2 * pi * 1.5 * 4.0);
            Assert.That(cold[0], Is.EqualTo(expected).Within(1e-9).Percent, "B with its base drag");
            Assert.That(lit[0], Is.EqualTo(cold[0]).Within(1e-12).Percent, "B's base is never filled");
        }

        static void StepAero(TestSimulation sim, long step) => sim.Aerodynamics.Step(sim.Universe, new StepContext(sim.Universe.Time, sim.Settings.FixedStep, step));

        /// <summary>The axial (vehicle-frame z) aerodynamic force recorded on the vehicle in its last step, N.</summary>
        static double AxialForce(VehicleState vehicle) => AxialForce(vehicle, -1);

        /// <summary>The same on one part (by instance id; −1 for all parts).</summary>
        static double AxialForce(VehicleState vehicle, int partInstanceId)
        {
            double sum = 0;
            PartForceRecords records = vehicle.Forces.Parts;
            for (int k = 0; k < records.Count; k++)
            {
                PartForceRecord record = records[k];
                if (record.Source == PartForceSource.Aerodynamic && (partInstanceId < 0 || record.PartInstanceId == partInstanceId))
                {
                    sum += record.Force.Z;
                }
            }

            return sum;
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
