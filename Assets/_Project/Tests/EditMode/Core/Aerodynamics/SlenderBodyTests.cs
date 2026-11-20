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
    /// The slender-body normal force against slender-body theory (Munk): a cone-cylinder (r 1 m; a cone of 2 calibres on a
    /// 10 m body) carries N = q·sin 2α·πr² at the nose's area centroid, 2/3 of the nose length from the tip. Cross-flow
    /// and skin friction are off in these parts, so the normal force is that term alone. Over the pole at 10 km.
    /// </summary>
    public sealed class SlenderBodyTests
    {
        const double Radius = 1.0, NoseCalibres = 2.0, NoseLength = NoseCalibres * 2 * Radius, BodyLength = 10.0, Speed = 250.0;
        const double Degree = MathD.DegreesToRadians;

        static readonly AeroCoefficients ConeAero = new AeroCoefficients(new AeroEnd(AeroCoefficients.OgiveFace, NoseCalibres, AeroCoefficients.ConeCentreOfPressure),
            new AeroEnd(AeroCoefficients.FlatFace), AeroCoefficients.BluntBase, 0, 0);

        static readonly AeroCoefficients BodyAero = new AeroCoefficients(new AeroEnd(AeroCoefficients.FlatFace), new AeroEnd(AeroCoefficients.FlatFace),
            AeroCoefficients.BluntBase, 0, 0);

        static TestSimulation Sim() => TestSimulation.Earth(new PartCatalog(new[]
        {
            new PartDefinition("cone", "Cone", 500, Radius, NoseLength, Vector3d.Zero, TestParts.StackNodes(0.5 * NoseLength), null, ConeAero),
            new PartDefinition("body", "Body", 5000, Radius, BodyLength, Vector3d.Zero, TestParts.StackNodes(0.5 * BodyLength), null, BodyAero),
        }));

        /// <summary>Cone at z = 0 (tip at +2), body below (z = −7, base at −12).</summary>
        static VehicleBlueprint ConeCylinder() => new VehicleBlueprint("Cone-cylinder", new[]
        {
            TestParts.Root(0, "cone"),
            TestParts.Below(1, "body", 0, -0.5 * (NoseLength + BodyLength)),
        }, new BlueprintStage[0]);

        /// <summary>Flies the cone-cylinder at <paramref name="alpha"/> in the YZ plane (nose-first, or tail-first) for one aerodynamics step.</summary>
        static VehicleState Fly(TestSimulation sim, double alpha, bool tailFirst, out double q)
        {
            double axial = tailFirst ? -Speed * System.Math.Cos(alpha) : Speed * System.Math.Cos(alpha);
            var air = new Vector3d(0, Speed * System.Math.Sin(alpha), axial);
            Vector3d r = TestBodies.EarthPole * (TestBodies.EarthRadius + 10000);
            VehicleState vehicle = sim.Factory.Create(ConeCylinder(), new VehiclePlacement(TestBodies.Earth,
                new StateVector(r, sim.Frames.RotationVelocityAt(TestBodies.Earth, r) + air), QuaternionD.Identity, Vector3d.Zero, Situation.Flying));
            sim.Aerodynamics.Step(sim.Universe, new StepContext(sim.Universe.Time, sim.Settings.FixedStep, sim.Universe.StepCount));
            q = sim.Conditions.For(vehicle.ReferenceBody, vehicle.Position, vehicle.Velocity, vehicle.Attitude).DynamicPressure;
            return vehicle;
        }

        [TestCase(2.0)]
        [TestCase(5.0)]
        public void Cone_cylinder_normal_force_is_q_sin_2_alpha_times_the_base_area_at_the_nose_area_centroid(double degrees)
        {
            TestSimulation sim = Sim();
            double alpha = degrees * Degree;
            VehicleState vehicle = Fly(sim, alpha, false, out double q);

            double expected = q * System.Math.Sin(2 * alpha) * System.Math.PI * Radius * Radius;
            Vector3d force = vehicle.Forces.Force;
            Assert.That(-force.Y, Is.EqualTo(expected).Within(1).Percent, "q·sin 2α·πr², against the cross-flow");
            Assert.That(force.X, Is.EqualTo(0).Within(1e-4 * expected), "in the plane of α");

            // Centre of pressure: torque_x = (z_cp − z_c)·(−F_y) ⇒ z_cp = z_c − τ_x / F_y; the tip is at +2, the centroid 2/3 of the nose below it.
            double centreOfMass = sim.Mass.Get(vehicle).CentreOfMass.Z;
            double centreOfPressure = centreOfMass - vehicle.Forces.Torque.X / force.Y;
            Assert.That(centreOfPressure, Is.EqualTo(0.5 * NoseLength - 2.0 / 3.0 * NoseLength).Within(1e-9));
        }

        [Test]
        public void Negative_angle_of_attack_mirrors_the_force_and_none_acts_at_zero()
        {
            VehicleState plus = Fly(Sim(), 4 * Degree, false, out _);
            VehicleState minus = Fly(Sim(), -4 * Degree, false, out _);
            VehicleState straight = Fly(Sim(), 0, false, out _);

            Assert.That(minus.Forces.Force.Y, Is.EqualTo(-plus.Forces.Force.Y).Within(1e-6 * System.Math.Abs(plus.Forces.Force.Y)));
            Assert.That(minus.Forces.Torque.X, Is.EqualTo(-plus.Forces.Torque.X).Within(1e-6 * System.Math.Abs(plus.Forces.Torque.X)));
            // Over the pole the co-rotating air is still to rounding (≈ 1e-14 m/s across), so "no force" is to that.
            double scale = System.Math.Abs(plus.Forces.Force.Y);
            Assert.That(System.Math.Abs(straight.Forces.Force.Y) + System.Math.Abs(straight.Forces.Force.X), Is.LessThan(1e-4 * scale), "no normal force at α = 0");
            Assert.That(straight.Forces.Torque.Magnitude, Is.LessThan(1e-4 * System.Math.Abs(plus.Forces.Torque.X)));
        }

        /// <summary>
        /// Tail-first the windward end is the body's flat base (the cone's base is shadowed from that side): the same
        /// q·sin 2α·πr² (α measured from the flight direction), at the base face, z = −12.
        /// </summary>
        [Test]
        public void Flying_tail_first_the_aft_geometry_carries_it()
        {
            TestSimulation sim = Sim();
            double alpha = 3 * Degree;
            VehicleState vehicle = Fly(sim, alpha, true, out double q);

            double expected = q * System.Math.Sin(2 * alpha) * System.Math.PI * Radius * Radius;
            Vector3d force = vehicle.Forces.Force;
            Assert.That(-force.Y, Is.EqualTo(expected).Within(1).Percent);
            double centreOfPressure = sim.Mass.Get(vehicle).CentreOfMass.Z - vehicle.Forces.Torque.X / force.Y;
            Assert.That(centreOfPressure, Is.EqualTo(-0.5 * NoseLength - BodyLength).Within(1e-9));
        }
    }
}
