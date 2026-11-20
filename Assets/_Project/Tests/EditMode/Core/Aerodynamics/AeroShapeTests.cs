using NUnit.Framework;
using Spatium.Core.Aerodynamics;
using Spatium.Core.Math;
using Spatium.Core.Orbits;
using Spatium.Core.Random;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Core.Aerodynamics
{
    /// <summary>
    /// The shape presets against their sources: a tangent ogive's slender-body force acts 0.466 L from its tip and a
    /// 3.7 → 9 m conical transition's at Barrowman's x̄ = 0.57 L with C_Nα = 2·(d₂² − d₁²)/d²; a heat-shield capsule flies
    /// statically stable shield-first with L/D ≈ tan α; cross-flow along a long body damps pitch about its middle; and the
    /// whole model only ever takes energy from the flow. Over the pole (the co-rotating air is still there).
    /// </summary>
    public sealed class AeroShapeTests
    {
        const double Degree = MathD.DegreesToRadians;

        static VehicleState Fly(TestSimulation sim, VehicleBlueprint blueprint, double altitude, Vector3d air, Vector3d omega, out FlightConditions conditions)
        {
            Vector3d r = TestBodies.EarthPole * (TestBodies.EarthRadius + altitude);
            VehicleState vehicle = sim.Factory.Create(blueprint, new VehiclePlacement(TestBodies.Earth,
                new StateVector(r, sim.Frames.RotationVelocityAt(TestBodies.Earth, r) + air), QuaternionD.Identity, omega, Situation.Flying));
            sim.Aerodynamics.Step(sim.Universe, new StepContext(sim.Universe.Time, sim.Settings.FixedStep, sim.Universe.StepCount));
            conditions = sim.Conditions.For(vehicle.ReferenceBody, vehicle.Position, vehicle.Velocity, vehicle.Attitude);
            return vehicle;
        }

        /// <summary>Only the slender-body term: no cross-flow, no friction.</summary>
        static AeroCoefficients SlenderOnly(AeroCoefficients aero) => aero.WithNormalForce(0).WithSkinFriction(0);

        static VehicleBlueprint Stack(params (string part, double z)[] parts)
        {
            var placements = new PartPlacement[parts.Length];
            placements[0] = new PartPlacement(0, parts[0].part, -1, null, null, new Vector3d(0, 0, parts[0].z), QuaternionD.Identity);
            for (int i = 1; i < parts.Length; i++)
            {
                placements[i] = TestParts.Below(i, parts[i].part, i - 1, parts[i].z);
            }

            return new VehicleBlueprint("Stack", placements, new BlueprintStage[0]);
        }

        static double CentreOfPressure(TestSimulation sim, VehicleState vehicle) =>
            sim.Mass.Get(vehicle).CentreOfMass.Z - vehicle.Forces.Torque.X / vehicle.Forces.Force.Y;

        /// <summary>A tangent-ogive nose (1.5 calibres on r 1 m: L = 3 m, tip at +1.5) on a body: N = q·sin 2α·πr² at 0.466 L from the tip.</summary>
        [Test]
        public void Ogive_nose_lift_acts_0_466_of_its_length_from_the_tip()
        {
            AeroCoefficients body = new AeroCoefficients(new AeroEnd(AeroCoefficients.FlatFace), new AeroEnd(AeroCoefficients.FlatFace), AeroCoefficients.BluntBase, 0, 0);
            var sim = TestSimulation.Earth(new PartCatalog(new[]
            {
                new PartDefinition("ogive", "Ogive", 500, 1.0, 3.0, Vector3d.Zero, TestParts.StackNodes(1.5), null, SlenderOnly(AeroCoefficients.OgiveNose)),
                new PartDefinition("body", "Body", 5000, 1.0, 10.0, Vector3d.Zero, TestParts.StackNodes(5.0), null, body),
            }));
            double alpha = 4 * Degree;
            VehicleState vehicle = Fly(sim, Stack(("ogive", 0), ("body", -6.5)), 10000, new Vector3d(0, 250 * System.Math.Sin(alpha), 250 * System.Math.Cos(alpha)),
                Vector3d.Zero, out FlightConditions air);

            Assert.That(-vehicle.Forces.Force.Y, Is.EqualTo(air.DynamicPressure * System.Math.Sin(2 * alpha) * System.Math.PI).Within(1).Percent);
            Assert.That(CentreOfPressure(sim, vehicle), Is.EqualTo(1.5 - 0.466 * 3.0).Within(1e-9));
        }

        /// <summary>
        /// A 3.7 m body on a 3.7 → 9 m conical transition (L 7 m, top at z = 0): the flow meets the annulus
        /// π(4.5² − 1.85²) — C_Nα = 2·(9² − 3.7²)/9² on the 9 m reference — and its force acts at
        /// x̄ = (L/3)·[1 + (1 − d₁/d₂)/(1 − (d₁/d₂)²)] = 0.5696 L below the narrow end.
        /// </summary>
        [Test]
        public void Conical_transition_lift_is_the_area_grown_at_Barrowmans_station()
        {
            AeroCoefficients noLift = new AeroCoefficients(new AeroEnd(AeroCoefficients.FlatFace), new AeroEnd(AeroCoefficients.FlatFace), AeroCoefficients.BluntBase, 0, 0, 0);
            var sim = TestSimulation.Earth(new PartCatalog(new[]
            {
                new PartDefinition("upper", "Upper", 20000, 1.85, 10.0, Vector3d.Zero, TestParts.StackNodes(5.0), null, noLift),
                new PartDefinition("adapter", "Adapter", 5000, 4.5, 7.0, Vector3d.Zero, TestParts.StackNodes(3.5), null,
                    SlenderOnly(AeroCoefficients.ConicalTransition(1.85, 4.5, 7.0))),
            }));
            double alpha = 3 * Degree;
            VehicleState vehicle = Fly(sim, Stack(("upper", 5.0), ("adapter", -3.5)), 10000, new Vector3d(0, 300 * System.Math.Sin(alpha), 300 * System.Math.Cos(alpha)),
                Vector3d.Zero, out FlightConditions air);

            double reference = System.Math.PI * 4.5 * 4.5;
            double slope = 2 * (9.0 * 9.0 - 3.7 * 3.7) / (9.0 * 9.0);
            Assert.That(-vehicle.Forces.Force.Y, Is.EqualTo(air.DynamicPressure * slope * 0.5 * System.Math.Sin(2 * alpha) * reference).Within(1).Percent, "q·C_Nα·½sin 2α·A_ref");
            double ratio = 3.7 / 9.0, station = 7.0 / 3.0 * (1 + (1 - ratio) / (1 - ratio * ratio));
            Assert.That(station / 7.0, Is.EqualTo(0.5696).Within(1e-4));
            Assert.That(CentreOfPressure(sim, vehicle), Is.EqualTo(-station).Within(1e-9));
        }

        /// <summary>
        /// A capsule (D 2.5 m, centre of mass 0.6 m toward the shield, on the axis) flying shield-first at α = 20°, Mach 6:
        /// L/D from the tilted axial force is tan 20° = 0.36 less the Newtonian normal force's share — between 0.30 and 0.40 —
        /// with the lift on the side the velocity leans off the shield's axis; and the moment about the centre of mass turns
        /// the shield back into the flow at ±α (statically stable).
        /// </summary>
        [TestCase(20.0)]
        [TestCase(-20.0)]
        public void Heat_shield_capsule_flies_stable_shield_first_with_L_over_D_about_tan_alpha(double degrees)
        {
            var sim = TestSimulation.Earth(new PartCatalog(new[]
            {
                new PartDefinition("capsule", "Capsule", 5000, 1.25, 2.4, new Vector3d(0, 0, -0.6), TestParts.StackNodes(1.2), null, AeroCoefficients.HeatShield),
            }));
            double alpha = degrees * Degree;
            var velocity = new Vector3d(0, 2000 * System.Math.Sin(alpha), -2000 * System.Math.Cos(alpha));
            VehicleState vehicle = Fly(sim, new VehicleBlueprint("Capsule", new[] { TestParts.Root(0, "capsule") }, new BlueprintStage[0]), 40000, velocity,
                Vector3d.Zero, out _);

            Vector3d force = vehicle.Forces.Force, along = velocity.Normalized;
            double drag = -Vector3d.Dot(force, along);
            Vector3d lift = force + along * drag;
            TestContext.WriteLine($"α {degrees}°: L/D {lift.Magnitude / drag:F3} (tan α {System.Math.Tan(System.Math.Abs(alpha)):F3}), pitching moment {vehicle.Forces.Torque.X:F0} N·m");
            Assert.That(lift.Magnitude / drag, Is.InRange(0.30, 0.40), "L/D");
            Assert.That(System.Math.Sign(lift.Y), Is.EqualTo(System.Math.Sign(alpha)), "lift on the side the velocity leans off the shield's axis");
            // Restoring: a torque about +X turns the shield's axis (−Z) toward +Y, i.e. toward a velocity leaning +Y.
            Assert.That(System.Math.Sign(vehicle.Forces.Torque.X), Is.EqualTo(System.Math.Sign(alpha)), "the moment turns the shield into the flow");
        }

        /// <summary>
        /// A 20 m cylinder flying straight (α = 0) while it pitches at ω about its middle: the local cross-flow ωz changes
        /// sign along it, so lumped at the centre it would feel nothing; integrated, the damping moment is
        /// −½ρ·C_n·2r·ω|ω|·∫z²|z|dz = −½ρ·C_n·2r·ω|ω|·(L/2)⁴/2 (3-point Gauss: +3.3 %).
        /// </summary>
        [Test]
        public void Cross_flow_along_a_long_body_damps_pitch_about_its_middle()
        {
            AeroCoefficients cylinder = new AeroCoefficients(new AeroEnd(AeroCoefficients.FlatFace), new AeroEnd(AeroCoefficients.FlatFace), AeroCoefficients.BluntBase,
                0, AeroCoefficients.DefaultNormalForce, 0);
            var sim = TestSimulation.Earth(new PartCatalog(new[]
            {
                new PartDefinition("long", "Long", 10000, 1.0, 20.0, Vector3d.Zero, TestParts.StackNodes(10.0), null, cylinder),
            }));
            const double omega = 0.2;
            VehicleState vehicle = Fly(sim, new VehicleBlueprint("Long", new[] { TestParts.Root(0, "long") }, new BlueprintStage[0]), 10000,
                new Vector3d(0, 0, 200), new Vector3d(omega, 0, 0), out FlightConditions air);

            double exact = -0.5 * air.Air.Density * AeroCoefficients.DefaultNormalForce * 2 * 1.0 * omega * omega * System.Math.Pow(10.0, 4) / 2;
            Assert.That(vehicle.Forces.Torque.X, Is.EqualTo(exact).Within(4).Percent);
        }

        /// <summary>
        /// The model only takes energy from the flow: for random air velocities (either way along the axis), angles of attack
        /// and rotation rates, every force does negative work on the local air-relative velocity at its point,
        /// Σ F_i·(v + ω × (p_i − c)) ≤ 0 — on an ogive / cylinder / conical transition / cylinder stack with a heat shield
        /// at its base (PCG32, fixed seed).
        /// </summary>
        [Test]
        public void Aerodynamic_forces_are_dissipative_for_any_flow_and_rotation()
        {
            var sim = TestSimulation.Earth(new PartCatalog(new[]
            {
                new PartDefinition("nose", "Nose", 1000, 1.85, 5.55, Vector3d.Zero, TestParts.StackNodes(2.775), null, AeroCoefficients.OgiveNose),
                new PartDefinition("body", "Body", 20000, 1.85, 10.0, Vector3d.Zero, TestParts.StackNodes(5.0), null),
                new PartDefinition("adapter", "Adapter", 5000, 4.5, 7.0, Vector3d.Zero, TestParts.StackNodes(3.5), null, AeroCoefficients.ConicalTransition(1.85, 4.5, 7.0)),
                new PartDefinition("core", "Core", 50000, 4.5, 12.0, Vector3d.Zero, TestParts.StackNodes(6.0), null),
                new PartDefinition("shield", "Shield", 2000, 4.5, 1.0, Vector3d.Zero, TestParts.StackNodes(0.5), null, AeroCoefficients.HeatShield),
            }));
            VehicleBlueprint stack = Stack(("nose", 0), ("body", -7.775), ("adapter", -16.275), ("core", -25.775), ("shield", -32.275));
            var random = new Pcg32(20261120, 7);
            for (int trial = 0; trial < 200; trial++)
            {
                var air = new Vector3d(Uniform(random, -300, 300), Uniform(random, -300, 300), Uniform(random, -900, 900));
                var omega = new Vector3d(Uniform(random, -0.5, 0.5), Uniform(random, -0.5, 0.5), Uniform(random, -0.5, 0.5));
                VehicleState vehicle = Fly(sim, stack, 12000, air, omega, out _);
                Vector3d centre = sim.Mass.Get(vehicle).CentreOfMass;
                double power = 0;
                PartForceRecords records = vehicle.Forces.Parts;
                for (int k = 0; k < records.Count; k++)
                {
                    PartForceRecord record = records[k];
                    power += Vector3d.Dot(record.Force, air + Vector3d.Cross(omega, record.Point - centre));
                }

                Assert.That(power, Is.LessThanOrEqualTo(1e-9 * air.Magnitude * vehicle.Forces.Force.Magnitude), $"trial {trial}: v {air}, ω {omega}");
                sim.Universe.Vehicles.Remove(vehicle);
            }
        }

        static double Uniform(Pcg32 random, double low, double high) => low + (high - low) * random.NextDouble();
    }
}
