using NUnit.Framework;
using Spatium.Core.Aerodynamics;
using Spatium.Core.Atmosphere;
using Spatium.Core.Math;
using Spatium.Core.Propulsion;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Core.Aerodynamics
{
    /// <summary>
    /// The as-built capsule's trim (M5 brief finding 4 and §D): its centre of mass toward the shield and offset sideways, the Newtonian
    /// shield (k = I₂/I₁ = 0.0951 at R_s = 1.2 D) through the sphere's centre, so it flies shield-first at α_t with
    /// z_cg = (R_s − x_cg)·k·tan α_t and L/D = tan(α − atan(N/A)). Asserted against the closed forms on the capsule and shield as the
    /// test mirror builds them (the shipping data's copy).
    /// </summary>
    public sealed class CapsuleTrimTests
    {
        const double Deg = MathD.DegreesToRadians;

        /// <summary>The capsule and shield's centre of mass: 0.078 m off the axis (the part's 0.0914 m × 3,325 / 3,895 kg) and 0.74 m (0.30 D) behind the shield face.</summary>
        [Test]
        public void The_capsule_centre_of_mass_is_toward_the_shield_and_off_the_axis()
        {
            Geometry g = Measure(TestLv9.Catalog());
            TestContext.WriteLine($"mass {g.Mass:F1} kg, z_cg {g.Lateral:F5} m, x_cg {g.Behind:F4} m from the face (D {2 * g.ShieldRadius:F2} m), R_s {g.SphereRadius:F3} m");
            // M6: + the capsule's 60 kg of RCS propellant now in tanks on its axis and the brief's 3.2 kg of LiOH in its dry mass.
            Assert.That(g.Mass, Is.EqualTo(TestLv9.CapsuleDry + TestSystems.CapsuleRcs + 570).Within(1e-9));
            Assert.That(g.Lateral, Is.EqualTo(TestLv9.CapsuleLateralCentreOfMass * TestLv9.CapsuleDry / g.Mass).Within(1e-9), "the stack's offset: the part's by mass");
            Assert.That(g.Lateral, Is.EqualTo(0.078).Within(0.0005), "brief §D: 0.078 m for L/D 0.325");
            Assert.That(g.Behind / (2 * g.ShieldRadius), Is.EqualTo(0.30).Within(0.01), "x_cg ≈ 0.30 D (Apollo 0.26–0.3 D)");
        }

        /// <summary>
        /// In a hypersonic flow (60 km, 7 km/s air-relative, Mach ≈ 22) the pitching moment about the centre of mass vanishes at the
        /// closed-form α_t within 0.3°; it restores (the moment turns α back toward trim: static stability, shield first); and L/D at trim is the closed form with
        /// the model's forces — the shield's axial A = q·S·C_A·cos²α and normal N = k·tan α·A, plus the backshell's base drag
        /// q·C_b·S_top·cos²α (C_b 0.01 at Mach ≥ 10) — within 0.002, ≈ 0.325 at 20° (brief §D, §H).
        /// </summary>
        [Test]
        public void It_trims_at_the_closed_form_angle_with_the_closed_form_lift_to_drag()
        {
            PartCatalog parts = TestLv9.Catalog();
            Geometry g = Measure(parts);
            double expected = ClosedFormTrim(parts);
            TestSimulation sim = TestSimulation.Earth(parts);
            VehicleState capsule = sim.Spawn(TestLv9.CapsuleStack(parts), new Vector3d(TestBodies.EarthRadius + 60_000, 0, 0), Vector3d.Zero, QuaternionD.Identity,
                Situation.Flying);

            // Bisection on the pitching moment over α ∈ [5°, 35°] (motion along (0, sin α, −cos α): the axis tilts toward the offset).
            double low = 5 * Deg, high = 35 * Deg;
            double lowMoment = Moment(sim, capsule, low, out _);
            for (int i = 0; i < 60; i++)
            {
                double middle = 0.5 * (low + high);
                double moment = Moment(sim, capsule, middle, out _);
                if (System.Math.Sign(moment) == System.Math.Sign(lowMoment))
                {
                    low = middle;
                    lowMoment = moment;
                }
                else
                {
                    high = middle;
                }
            }

            double trim = 0.5 * (low + high);
            double slope = (Moment(sim, capsule, trim + 0.5 * Deg, out _) - Moment(sim, capsule, trim - 0.5 * Deg, out _)) / (1 * Deg);
            Moment(sim, capsule, trim, out Vector3d force);
            var motion = new Vector3d(0, System.Math.Sin(trim), -System.Math.Cos(trim));
            double drag = -Vector3d.Dot(force, motion);
            double lift = (force + motion * drag).Magnitude;

            AeroEnd shield = parts.Get("heatshield_2m5").Aero.Bottom;
            double mach = 7000 / sim.Atmosphere.At(TestBodies.Earth, 60_000).SpeedOfSound;
            double axial = shield.FaceDrag.At(mach) * System.Math.PI * g.ShieldRadius * g.ShieldRadius;
            double normal = shield.ShieldNormalRatio * System.Math.Tan(trim) * axial;
            double backshell = parts.Get("capsule_2m5").Aero.BaseDrag.At(mach) * System.Math.PI * 1.2761 * 1.2761;
            double closedForm = System.Math.Tan(trim - System.Math.Atan(normal / (axial + backshell)));
            double shieldOnly = System.Math.Tan(trim - System.Math.Atan(shield.ShieldNormalRatio * System.Math.Tan(trim)));
            TestContext.WriteLine($"trim {trim / Deg:F3}° (closed form {expected / Deg:F3}°), dM/dα {slope:E3} N·m/rad, L/D {lift / drag:F4} " +
                                  $"(closed form {closedForm:F4}; shield alone {shieldOnly:F4}), k {shield.ShieldNormalRatio:F4}, Mach {mach:F1}");

            Assert.That(trim, Is.EqualTo(expected).Within(0.3 * Deg), "trim angle");
            // A positive moment about X turns the body so the motion's angle in it falls (d' = R_x(−θ)·d: α → α − θ): restoring means
            // the moment grows with α.
            Assert.That(slope, Is.GreaterThan(0), "statically stable shield-first");
            Assert.That(lift / drag, Is.EqualTo(closedForm).Within(0.002), "L/D at trim");
            Assert.That(shield.ShieldNormalRatio, Is.EqualTo(0.0951).Within(0.0001), "k = sin⁴θc/(1 − cos⁴θc) at R_s = 1.2 D");
        }

        /// <summary>The closed-form trim α_t = atan(z_cg / ((R_s − x_cg)·k)) of the capsule stack (brief §D).</summary>
        public static double ClosedFormTrim(PartCatalog parts)
        {
            Geometry g = Measure(parts);
            double k = parts.Get("heatshield_2m5").Aero.Bottom.ShieldNormalRatio;
            return System.Math.Atan(g.Lateral / ((g.SphereRadius - g.Behind) * k));
        }

        /// <summary>The pitching moment (about body X) with the capsule moving along (0, sin α, −cos α) at 7 km/s through the 60 km air; its aero force (vehicle frame).</summary>
        static double Moment(TestSimulation sim, VehicleState capsule, double alpha, out Vector3d force)
        {
            var motion = new Vector3d(0, System.Math.Sin(alpha), -System.Math.Cos(alpha));
            Vector3d air = motion * 7000;
            capsule.Attitude = QuaternionD.Identity;
            capsule.AngularVelocity = Vector3d.Zero;
            capsule.Velocity = air + sim.Frames.RotationVelocityAt(capsule.ReferenceBody, capsule.Position);
            capsule.Forces.Clear();
            sim.Aerodynamics.Step(sim.Universe, new StepContext(sim.Universe.Time, 0.02, sim.Universe.StepCount));
            force = capsule.Forces.Force;
            return capsule.Forces.Torque.X;
        }

        struct Geometry
        {
            public double Mass, Lateral, Behind, ShieldRadius, SphereRadius;
        }

        /// <summary>The stack's centre of mass against its shield: lateral offset, distance behind the shield face, the sphere radius.</summary>
        static Geometry Measure(PartCatalog parts)
        {
            var sim = new TestSimulation(new PointMassGravity(0), new VacuumAtmosphere(), new VacuumAmbient(), new NoTerrain(), parts);
            VehicleState capsule = sim.SpawnFlying(TestLv9.CapsuleStack(parts));
            MassProperties mass = sim.Mass.Get(capsule);
            PartState shield = capsule.Parts[capsule.IndexOfPart(TestLv9.HeatShield)];
            PartDefinition definition = parts.Get(shield.DefinitionId);
            double face = shield.Position.Z - 0.5 * definition.Length;
            return new Geometry
            {
                Mass = mass.Mass,
                Lateral = System.Math.Sqrt(mass.CentreOfMass.X * mass.CentreOfMass.X + mass.CentreOfMass.Y * mass.CentreOfMass.Y),
                Behind = mass.CentreOfMass.Z - face,
                ShieldRadius = definition.Radius,
                SphereRadius = definition.Aero.Bottom.ShieldNoseRadius(definition.Radius),
            };
        }
    }
}
