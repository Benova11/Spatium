using NUnit.Framework;
using Spatium.Core.Flight;
using Spatium.Core.Math;
using Spatium.Core.Orbits;
using Spatium.Core.Propulsion;
using Spatium.Core.Vehicles;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Sim
{
    /// <summary>Conservation and determinism guards over the whole Core loop (rules §11.5, §12).</summary>
    public sealed class SimulationGuardTests
    {
        const double EarthMu = 3.986004418e14;
        const double EarthRadius = 6.371e6;

        [Test]
        public void Circular_orbit_under_RK4_at_the_fixed_step_conserves_energy_and_radius_over_one_orbit()
        {
            var sim = TestSimulation.PointMass(EarthMu);
            double r = 6.771e6; // 400 km
            double speed = System.Math.Sqrt(EarthMu / r);
            double period = 2 * System.Math.PI * System.Math.Sqrt(r * r * r / EarthMu);
            VehicleState vehicle = sim.Spawn(TestParts.PodOnly(), new Vector3d(r, 0, 0), new Vector3d(0, speed, 0), QuaternionD.Identity, Situation.Flying);
            sim.KeepOffRails(vehicle); // the integrator is under test, not the analytic coast
            double energy0 = 0.5 * speed * speed - EarthMu / r;

            double worstRadius = 0;
            double worstEnergy = 0;
            int steps = (int)System.Math.Round(period / sim.Settings.FixedStep);
            for (int i = 0; i < steps; i++)
            {
                sim.Steps(1);
                double radius = vehicle.Position.Magnitude;
                double energy = 0.5 * vehicle.Velocity.SqrMagnitude - EarthMu / radius;
                worstRadius = System.Math.Max(worstRadius, System.Math.Abs(radius - r));
                worstEnergy = System.Math.Max(worstEnergy, System.Math.Abs((energy - energy0) / energy0));
            }

            TestContext.WriteLine($"one orbit ({steps} steps): radius error {worstRadius} m, relative energy error {worstEnergy}");
            // RK4's local error at h = 0.02 s against a 5,500 s orbit is ~(h/T)^5: the bounds leave room for rounding only.
            Assert.That(worstRadius, Is.LessThan(1e-5), "radius within 0.01 mm");
            Assert.That(worstEnergy, Is.LessThan(1e-12), "specific energy");
            Assert.That(Vector3d.Distance(vehicle.Position, new Vector3d(r, 0, 0)), Is.LessThan(speed * sim.Settings.FixedStep),
                "back at the start after one period (within one step's travel)");
        }

        [Test]
        public void Torque_free_tumbling_conserves_angular_momentum_and_kinetic_energy()
        {
            // An asymmetric body (three distinct, off-axis principal moments) spun near its intermediate axis.
            var blueprint = new VehicleBlueprint("Tumbler", new[]
            {
                TestParts.Root(0, "cyl-a"),
                new PartPlacement(1, "cyl-b", 0, "top", "bottom", new Vector3d(0, 0, -3), QuaternionD.AxisAngle(Vector3d.UnitX, System.Math.PI / 2)),
                new PartPlacement(2, "cyl-a", 0, "top", "bottom", new Vector3d(2.5, 0.5, -1), QuaternionD.AxisAngle(Vector3d.UnitY, 0.4)),
            }, new BlueprintStage[0]);
            TestSimulation sim = TestSimulation.FreeSpace();
            VehicleState vehicle = sim.Factory.Create(blueprint, new VehiclePlacement(
                TestSimulation.Body, new StateVector(Vector3d.Zero, Vector3d.Zero), QuaternionD.Identity,
                new Vector3d(0.05, 1.5, 0.08), Situation.Flying));

            Matrix3d inertia = sim.Mass.Get(vehicle).Inertia;
            Vector3d l0 = vehicle.Attitude.Rotate(inertia * vehicle.AngularVelocity);
            double e0 = 0.5 * Vector3d.Dot(vehicle.AngularVelocity, inertia * vehicle.AngularVelocity);

            double worstL = 0;
            double worstE = 0;
            for (int i = 0; i < 3000; i++) // 60 s, several tumbles
            {
                sim.Steps(1);
                Vector3d l = vehicle.Attitude.Rotate(inertia * vehicle.AngularVelocity);
                double e = 0.5 * Vector3d.Dot(vehicle.AngularVelocity, inertia * vehicle.AngularVelocity);
                worstL = System.Math.Max(worstL, (l - l0).Magnitude / l0.Magnitude);
                worstE = System.Math.Max(worstE, System.Math.Abs(e - e0) / e0);
            }

            TestContext.WriteLine($"60 s tumble: relative |ΔL| {worstL}, relative ΔE {worstE}");
            Assert.That(worstL, Is.LessThan(1e-8), "inertial angular momentum (1.6e-5 without the Magnus term)");
            Assert.That(worstE, Is.LessThan(1e-9), "rotational kinetic energy");
        }

        /// <summary>
        /// A full two-stage flight from the pad under Earth gravity: stability assist, staging, a prograde hold. Inputs
        /// change only at even step counts so frame patterns that take steps in pairs see the same inputs.
        /// </summary>
        static TestSimulation Fly(double[] framePattern, int steps)
        {
            var sim = TestSimulation.PointMass(EarthMu);
            VehicleState vehicle = sim.Spawn(TestParts.TwoStage(), new Vector3d(0, 0, EarthRadius), new Vector3d(0, 465, 0),
                QuaternionD.AxisAngle(Vector3d.UnitY, 0.05), Situation.Prelaunch);

            int frame = 0;
            while (sim.Universe.StepCount < steps)
            {
                long n = sim.Universe.StepCount;
                int stages = n >= 300 ? 2 : n >= 10 ? 1 : 0;
                AttitudeMode mode = n >= 400 ? AttitudeMode.Prograde : AttitudeMode.StabilityAssist;
                sim.Input(vehicle, n >= 500 ? 0.6 : 1.0, mode, Vector3d.Zero, stages);
                sim.Coordinator.Advance(framePattern[frame++ % framePattern.Length]);
            }

            return sim;
        }

        [Test]
        public void Two_runs_with_the_same_inputs_are_bit_identical()
        {
            TestSimulation a = Fly(new[] { 0.02 }, 600);
            TestSimulation b = Fly(new[] { 0.02 }, 600);

            Assert.That(a.Universe.Vehicles.Count, Is.EqualTo(2), "the scenario staged");
            Assert.That(StateHash.Of(b.Universe), Is.EqualTo(StateHash.Of(a.Universe)));
        }

        [Test]
        public void Frame_timing_does_not_change_the_state_reached_after_the_same_steps()
        {
            TestSimulation steady = Fly(new[] { 0.02 }, 600);
            TestSimulation uneven = Fly(new[] { 0.013, 0.027, 0.004, 0.036 }, 600);

            Assert.That(uneven.Universe.StepCount, Is.EqualTo(steady.Universe.StepCount));
            Assert.That(StateHash.Of(uneven.Universe), Is.EqualTo(StateHash.Of(steady.Universe)));
        }
    }
}
