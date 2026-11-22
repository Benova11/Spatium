using NUnit.Framework;
using Spatium.Core.Bodies;
using Spatium.Core.Flight;
using Spatium.Core.Math;
using Spatium.Core.Simulation;
using Spatium.Core.Terrain;
using Spatium.Core.Vehicles;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Core.Contact
{
    /// <summary>
    /// Water and land outcomes (M5 brief §G, acceptance): the capsule meeting the sea at 8.5 m/s splashes down and is held apex up at sea
    /// level with no drift over a day of warp; at 12 m/s the splashdown is hard; above 15 m/s it is destroyed. A hull meeting land at
    /// 8 m/s lands hard (4–9 m/s), at 10 m/s it is destroyed. The sea is a land/sea mask that is all water.
    /// </summary>
    public sealed class WaterContactTests
    {
        const double Deg = MathD.DegreesToRadians;

        [Test]
        public void At_8_5_metres_a_second_it_splashes_down_and_floats_apex_up_through_a_day_of_warp()
        {
            TestSimulation sim = Sea();
            VehicleState capsule = Drop(sim, 8.5);
            sim.StepUntil(() => capsule.Situation != Situation.Flying, 2000);
            TouchdownReport report = capsule.Touchdown.LastReport;
            TestContext.WriteLine($"{capsule.Situation}: {report.Surface} {report.Outcome}, sink {report.SinkRate:F3} m/s, horizontal {report.HorizontalSpeed:F3} m/s");
            Assert.That(capsule.Situation, Is.EqualTo(Situation.Splashed));
            Assert.That(report.Surface, Is.EqualTo(SurfaceKind.Water));
            Assert.That(report.Outcome, Is.EqualTo(TouchdownOutcome.Landed), "within the splashdown limits");
            Assert.That(report.SinkRate, Is.EqualTo(8.5).Within(0.2));
            Assert.That(Vector3d.Angle(capsule.Attitude.Rotate(Vector3d.UnitZ), capsule.Position), Is.LessThan(1e-9), "apex up");

            Vector3d anchored = BodyFixed(sim, capsule);
            sim.Clock.RequestWarpRate(10000);
            double end = sim.Universe.Time + 86400;
            while (sim.Universe.Time < end)
            {
                sim.Coordinator.Advance(0.05);
            }

            sim.Clock.RequestWarpRate(1);
            double drift = (BodyFixed(sim, capsule) - anchored).Magnitude;
            TestContext.WriteLine($"after a day: drift {drift:E2} m, {capsule.Situation}");
            Assert.That(capsule.Situation, Is.EqualTo(Situation.Splashed));
            Assert.That(drift, Is.LessThan(1e-3));
        }

        [Test]
        public void At_12_metres_a_second_the_splashdown_is_hard()
        {
            TestSimulation sim = Sea();
            VehicleState capsule = Drop(sim, 12);
            sim.StepUntil(() => capsule.Situation != Situation.Flying, 2000);
            Assert.That(capsule.Situation, Is.EqualTo(Situation.Splashed));
            Assert.That(capsule.Touchdown.LastReport.Outcome, Is.EqualTo(TouchdownOutcome.HardLanding));
            Assert.That(capsule.Touchdown.LastReport.Exceeded & TouchdownLimit.SinkRate, Is.EqualTo(TouchdownLimit.SinkRate));
        }

        [Test]
        public void Above_15_metres_a_second_the_sea_destroys_it()
        {
            TestSimulation sim = Sea();
            VehicleState capsule = Drop(sim, 16);
            sim.StepUntil(() => capsule.Situation != Situation.Flying, 2000);
            Assert.That(capsule.Situation, Is.EqualTo(Situation.Destroyed));
            Assert.That(sim.Events.Destroyed[0].Cause, Is.EqualTo(DestructionCause.Impact));
        }

        /// <summary>A hull on land (the pod, no legs): 8 m/s lands hard (above 4 m/s), 10 m/s is destroyed (above 9 m/s).</summary>
        [Test]
        public void On_land_a_hull_lands_hard_at_8_and_is_destroyed_at_10_metres_a_second()
        {
            TestSimulation hard = TestSimulation.Earth();
            VehicleState pod = DropPod(hard, 8);
            hard.StepUntil(() => pod.Situation != Situation.Flying, 3000);
            TouchdownReport report = pod.Touchdown.LastReport;
            TestContext.WriteLine($"8 m/s: {pod.Situation} {report?.Surface} {report?.Outcome} sink {report?.SinkRate:F2}");
            Assert.That(pod.Situation, Is.EqualTo(Situation.Landed));
            Assert.That(report.Surface, Is.EqualTo(SurfaceKind.Land));
            Assert.That(report.Outcome, Is.EqualTo(TouchdownOutcome.HardLanding));

            TestSimulation crash = TestSimulation.Earth();
            VehicleState lost = DropPod(crash, 10);
            crash.StepUntil(() => lost.Situation != Situation.Flying, 3000);
            Assert.That(lost.Situation, Is.EqualTo(Situation.Destroyed));
        }

        static TestSimulation Sea()
        {
            TestSimulation sim = TestSimulation.Earth(TestLv9.Catalog());
            sim.LandSea.Register(TestBodies.Earth, new LandSeaMask(8, 4, 67.5 * Deg, -157.5 * Deg, -45 * Deg, 45 * Deg, new byte[] { 0xFF, 0xFF, 0xFF, 0xFF }));
            return sim;
        }

        /// <summary>The capsule apex up, its shield 0.3 m above the sea at 150° W, sinking at <paramref name="speed"/>.</summary>
        static VehicleState Drop(TestSimulation sim, double speed)
        {
            var where = new GeodeticCoordinate(0, -150 * Deg, 1.3);
            Vector3d position = sim.Frames.SurfacePosition(TestBodies.Earth, where, sim.Universe.Time);
            QuaternionD local = sim.Frames.LocalFrameToInertial(TestBodies.Earth, where, sim.Universe.Time);
            VehicleState capsule = sim.Spawn(TestLv9.CapsuleStack(sim.Parts), position,
                sim.Frames.RotationVelocityAt(TestBodies.Earth, position) - position.Normalized * speed, local, Situation.Flying);
            capsule.AngularVelocity = local.Inverse.Rotate(sim.Frames.AngularVelocity(TestBodies.Earth));
            sim.Inputs.Write(capsule.Id, new ControlInput(0, 0, 0, 0, AttitudeMode.Free, Vector3d.Zero, 0));
            return capsule;
        }

        /// <summary>The test pod (bottom 1 m below its origin) 0.2 m above flat land, sinking at <paramref name="speed"/>.</summary>
        static VehicleState DropPod(TestSimulation sim, double speed)
        {
            var where = new GeodeticCoordinate(0, 0.3, 1.2);
            Vector3d position = sim.Frames.SurfacePosition(TestBodies.Earth, where, 0);
            QuaternionD attitude = sim.Frames.LocalFrameToInertial(TestBodies.Earth, where, 0);
            return sim.Factory.Create(TestParts.PodOnly(), new VehiclePlacement(TestBodies.Earth,
                new Spatium.Core.Orbits.StateVector(position, sim.Frames.RotationVelocityAt(TestBodies.Earth, position) - position.Normalized * speed), attitude,
                attitude.Inverse.Rotate(sim.Frames.AngularVelocity(TestBodies.Earth)), Situation.Flying));
        }

        static Vector3d BodyFixed(TestSimulation sim, VehicleState vehicle) =>
            sim.Frames.BodyFixedToInertial(TestBodies.Earth, sim.Universe.Time).Inverse.Rotate(vehicle.Position);
    }
}
