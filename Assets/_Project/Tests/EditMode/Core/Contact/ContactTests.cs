using NUnit.Framework;
using Spatium.Core.Bodies;
using Spatium.Core.Flight;
using Spatium.Core.Math;
using Spatium.Core.Orbits;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Core.Contact
{
    /// <summary>Pad placement, the surface hold and ground contact v0 against analytic values.</summary>
    public sealed class ContactTests
    {
        static double BottomAltitude(TestSimulation sim, VehicleState vehicle)
        {
            GeodeticCoordinate where = sim.Frames.ToGeodetic(vehicle.ReferenceBody, vehicle.Position, sim.Universe.Time);
            Vector3d up = vehicle.Attitude.Inverse.Rotate(vehicle.Position.Normalized);
            return where.Altitude - Vector3d.Dot(sim.Mass.Get(vehicle).CentreOfMass, up) + sim.Extents.LowestPoint(vehicle.Parts, up);
        }

        [Test]
        public void Pad_placement_stands_the_vehicle_upright_north_up_with_its_bottom_on_the_pad()
        {
            TestSimulation sim = TestSimulation.Earth();
            LaunchSite site = TestVehicles.Cape;
            VehicleState vehicle = sim.SpawnOnPad(TestVehicles.TwoStageLauncher(), site);

            QuaternionD local = sim.Frames.LocalFrameToInertial(site.Body, site.Location, sim.Universe.Time);
            Assert.That(Vector3d.Distance(vehicle.Attitude.Rotate(Vector3d.UnitZ), local.Rotate(Vector3d.UnitZ)), Is.LessThan(1e-12), "nose up");
            Assert.That(Vector3d.Distance(vehicle.Attitude.Rotate(Vector3d.UnitY), local.Rotate(Vector3d.UnitY)), Is.LessThan(1e-12), "+Y north");

            // The engine bells hang lowest: their bottom is 62.25 m below the capsule origin.
            Assert.That(sim.Extents.LowestPoint(vehicle.Parts, Vector3d.UnitZ), Is.EqualTo(-62.25).Within(1e-12));
            GeodeticCoordinate reference = sim.Frames.ToGeodetic(site.Body, sim.Reader(vehicle).ReferencePosition, sim.Universe.Time);
            Assert.That(reference.Altitude, Is.EqualTo(site.Location.Altitude + 62.25).Within(1e-6));
            Assert.That(reference.Latitude, Is.EqualTo(site.Location.Latitude).Within(1e-12));
            Assert.That(reference.Longitude, Is.EqualTo(site.Location.Longitude).Within(1e-12));
            Assert.That(BottomAltitude(sim, vehicle), Is.EqualTo(site.Location.Altitude).Within(1e-6));

            Vector3d groundVelocity = sim.Frames.RotationVelocityAt(site.Body, vehicle.Position);
            Assert.That(Vector3d.Distance(vehicle.Velocity, groundVelocity), Is.LessThan(1e-9), "co-rotating");
            Assert.That(vehicle.Situation, Is.EqualTo(Situation.Prelaunch));
        }

        [Test]
        public void Released_with_thrust_below_weight_it_settles_landed_and_does_not_sink_then_lifts_off_at_full_throttle()
        {
            TestSimulation sim = TestSimulation.Earth();
            VehicleState vehicle = sim.SpawnOnPad(TestParts.TwoStage(), TestVehicles.Cape);
            double pad = TestVehicles.Cape.Location.Altitude;
            double weight = sim.Mass.Get(vehicle).Mass * TestBodies.EarthMu / (TestBodies.EarthRadius * TestBodies.EarthRadius);
            double throttle = 0.3;
            Assert.That(throttle * TestParts.EngineS1Thrust, Is.LessThan(weight), "TWR < 1");

            sim.Input(vehicle, throttle, AttitudeMode.StabilityAssist, Vector3d.Zero, 1);
            // Contact v1: it settles on its rim springs and is held after the settling dwell (brief §G: within 3 s).
            int settling = sim.StepUntil(() => vehicle.Situation == Situation.Landed, 150);
            TestContext.WriteLine($"landed after {settling} steps");
            Assert.That(vehicle.Situation, Is.EqualTo(Situation.Landed));
            Assert.That(sim.Events.Touchdowns.Count, Is.EqualTo(1));
            Assert.That(sim.Events.Touchdowns[0].Speed, Is.LessThan(0.5), "it only settled");

            GeodeticCoordinate start = sim.Frames.ToGeodetic(vehicle.ReferenceBody, sim.Reader(vehicle).ReferencePosition, sim.Universe.Time);
            sim.Steps(1000); // 20 s burning on the pad
            GeodeticCoordinate end = sim.Frames.ToGeodetic(vehicle.ReferenceBody, sim.Reader(vehicle).ReferencePosition, sim.Universe.Time);
            Assert.That(vehicle.Situation, Is.EqualTo(Situation.Landed));
            Assert.That(end.Altitude, Is.EqualTo(start.Altitude).Within(1e-6), "does not sink");
            Assert.That(end.Latitude, Is.EqualTo(start.Latitude).Within(1e-12));
            Assert.That(end.Longitude, Is.EqualTo(start.Longitude).Within(1e-12));
            Assert.That(BottomAltitude(sim, vehicle), Is.EqualTo(pad).Within(0.05), "bottom on the pad (centre of mass moved as propellant drained)");

            sim.Input(vehicle, 1.0, AttitudeMode.StabilityAssist, Vector3d.Zero, 1);
            sim.Steps(100);
            Assert.That(vehicle.Situation, Is.EqualTo(Situation.Flying));
            Assert.That(BottomAltitude(sim, vehicle), Is.GreaterThan(pad + 1), "lifted off");
        }

        /// <summary>Drops a pod from <paramref name="height"/> (bottom above the ground) at the equator, at rest relative to the ground.</summary>
        static VehicleState Drop(TestSimulation sim, double height)
        {
            var where = new GeodeticCoordinate(0, 0.3, 0);
            double reference = height + 1.0; // the pod's bottom is 1 m below its origin
            Vector3d position = sim.Frames.SurfacePosition(TestBodies.Earth, new GeodeticCoordinate(where.Latitude, where.Longitude, reference), 0);
            QuaternionD attitude = sim.Frames.LocalFrameToInertial(TestBodies.Earth, where, 0);
            Vector3d omega = attitude.Inverse.Rotate(sim.Frames.AngularVelocity(TestBodies.Earth));
            return sim.Factory.Create(TestParts.PodOnly(), new VehiclePlacement(TestBodies.Earth,
                new StateVector(position, sim.Frames.RotationVelocityAt(TestBodies.Earth, position)), attitude, omega, Situation.Flying));
        }

        /// <summary>√(2 g h) with the effective gravity at the equator, μ/R² − ω²R.</summary>
        static double ImpactSpeed(double height)
        {
            double omega = MathD.TwoPi / TestBodies.EarthSiderealDay;
            double g = TestBodies.EarthMu / (TestBodies.EarthRadius * TestBodies.EarthRadius) - omega * omega * TestBodies.EarthRadius;
            return System.Math.Sqrt(2 * g * height);
        }

        [Test]
        public void Dropped_from_100_m_it_is_destroyed_at_the_free_fall_impact_speed()
        {
            TestSimulation sim = TestSimulation.EarthWithoutAir();
            VehicleState pod = Drop(sim, 100);
            sim.StepUntil(() => pod.Situation == Situation.Destroyed, 1000);

            Assert.That(sim.Events.Destroyed.Count, Is.EqualTo(1));
            VehicleDestroyed destroyed = sim.Events.Destroyed[0];
            Assert.That(destroyed.Cause, Is.EqualTo(DestructionCause.Impact));
            Assert.That(destroyed.ImpactSpeed, Is.EqualTo(ImpactSpeed(100)).Within(1).Percent);
            TestContext.WriteLine($"impact {destroyed.ImpactSpeed:F3} m/s, √(2gh) {ImpactSpeed(100):F3} m/s");

            Vector3d last = pod.Position;
            sim.Steps(10);
            Assert.That(pod.Position, Is.EqualTo(last), "a destroyed vehicle keeps its last state");
        }

        /// <summary>Below the hull's destruction speed on land (9 m/s) a pod lands and stays: 1 m gives √(2gh) = 4.4 m/s.</summary>
        [Test]
        public void Dropped_from_1_m_it_lands_and_stays_on_the_ground()
        {
            TestSimulation sim = TestSimulation.Earth();
            VehicleState pod = Drop(sim, 1);
            Assert.That(ImpactSpeed(1), Is.LessThan(Spatium.Core.Contact.ContactSettings.Default.Surfaces.For(Spatium.Core.Terrain.SurfaceKind.Land).DestructionSpeed));
            int steps = sim.StepUntil(() => pod.Situation == Situation.Landed, 150); // the fall (0.45 s), bounces, the settling dwell
            TestContext.WriteLine($"landed after {steps} steps");

            Assert.That(sim.Events.Touchdowns.Count, Is.EqualTo(1));
            Assert.That(sim.Events.Touchdowns[0].Speed, Is.EqualTo(ImpactSpeed(1)).Within(5).Percent);
            sim.Steps(500);
            Assert.That(pod.Situation, Is.EqualTo(Situation.Landed));
            Assert.That(BottomAltitude(sim, pod), Is.EqualTo(0).Within(1e-6));
        }
    }
}
