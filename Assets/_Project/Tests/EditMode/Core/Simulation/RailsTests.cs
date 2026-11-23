using System.Collections.Generic;
using NUnit.Framework;
using Spatium.Core.Bodies;
using Spatium.Core.Flight;
using Spatium.Core.Math;
using Spatium.Core.Orbits;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Core.Simulation
{
    /// <summary>Per-vehicle regimes: debris goes on rails while the active vehicle burns, and is integrated again to its impact.</summary>
    public sealed class RailsTests
    {
        static List<Situation> SituationsOf(TestSimulation sim, VehicleId id)
        {
            var path = new List<Situation>();
            foreach (SituationChanged change in sim.Events.Situations)
            {
                if (change.Vehicle == id)
                {
                    if (path.Count == 0)
                    {
                        path.Add(change.From);
                    }

                    path.Add(change.To);
                }
            }

            return path;
        }

        [Test]
        public void Spent_first_stage_coasts_on_rails_while_the_upper_stage_burns_and_is_destroyed_at_ground_impact()
        {
            TestSimulation sim = TestSimulation.Earth();
            var where = new GeodeticCoordinate(0.2, 0.4, 200000);
            Vector3d r = sim.Frames.SurfacePosition(TestBodies.Earth, where, 0);
            QuaternionD local = sim.Frames.LocalFrameToInertial(TestBodies.Earth, where, 0);
            Vector3d up = local.Rotate(Vector3d.UnitZ), east = local.Rotate(Vector3d.UnitX);
            Vector3d v = sim.Frames.RotationVelocityAt(TestBodies.Earth, r) + up * 1500 + east * 1000;
            VehicleState upper = sim.Factory.Create(TestParts.TwoStage(),
                new VehiclePlacement(TestBodies.Earth, new StateVector(r, v), QuaternionD.LookRotation(up, east), Vector3d.Zero, Situation.Flying));

            // Stage 0 (clamp, lower engine) for one step, then stage 1: separate and light the upper engine. The spent stage
            // is off rails while its engine spools down, then goes on rails.
            sim.ProgramInput(upper, 1, AttitudeMode.StabilityAssist, Vector3d.Zero, 1);
            sim.Steps(1);
            sim.ProgramInput(upper, 1, AttitudeMode.StabilityAssist, Vector3d.Zero, 2);
            sim.Steps(2);
            Assert.That(sim.Universe.Vehicles.Count, Is.EqualTo(2));
            VehicleState spent = sim.Universe.Vehicles[1];
            Assert.That(spent.Situation, Is.EqualTo(Situation.Coasting), "the spent stage goes on rails straight away");
            Assert.That(upper.Situation, Is.EqualTo(Situation.Flying), "the upper stage burns, integrated");

            // Predict the spent stage's path analytically: it must follow its own Kepler arc while on rails.
            double t0 = sim.Universe.Time;
            StateVector spentStart = spent.State;
            sim.Steps(500);
            StateVector predicted = sim.OrbitMath.Propagate(spentStart, TestBodies.EarthMu, sim.Universe.Time - t0);
            Assert.That(Vector3d.Distance(spent.Position, predicted.Position), Is.LessThan(1e-4), "on rails = Kepler");

            for (int frame = 0; frame < 200000 && spent.Situation != Situation.Destroyed; frame++)
            {
                sim.Coordinator.Advance(sim.Settings.FixedStep);
            }

            Assert.That(SituationsOf(sim, spent.Id), Is.EqualTo(new[] { Situation.Flying, Situation.Coasting, Situation.Flying, Situation.Destroyed }),
                "on rails above the atmosphere, integrated from its top down to the ground");
            // Tumbling into the air on unpressurised-shell limits, the spent stage may break up on the way down (its pieces
            // fall too): the spent stage itself is destroyed at the ground, slowed by the air well below its vacuum ~2 km/s.
            VehicleDestroyed impact = default;
            foreach (VehicleDestroyed destroyed in sim.Events.Destroyed)
            {
                Assert.That(destroyed.Vehicle, Is.Not.EqualTo(upper.Id), "only spent pieces come down");
                impact = destroyed.Vehicle == spent.Id ? destroyed : impact;
            }

            Assert.That(impact.Vehicle, Is.EqualTo(spent.Id), "the spent stage hit the ground");
            Assert.That(impact.ImpactSpeed, Is.GreaterThan(10).And.LessThan(1000));
            Assert.That(upper.Situation, Is.Not.EqualTo(Situation.Destroyed), "the upper stage flies on");
            Assert.That(sim.Orbits.TryGet(upper.Id, out OrbitReadout readout), Is.True);
            Assert.That(readout.Local.Altitude, Is.GreaterThan(200000));
            TestContext.WriteLine($"spent stage destroyed at t = {impact.Time:F1} s at {impact.ImpactSpeed:F0} m/s ({sim.Events.Broken.Count} break-ups on the way); " +
                                  $"upper stage at {readout.Local.Altitude / 1000:F0} km, {upper.Situation}");
        }

        [Test]
        public void A_slowly_tumbling_asymmetric_vehicle_keeps_its_angular_momentum_on_rails()
        {
            // Two cylinders, the lower turned on its side: three different principal moments. Spun at 0.007 rad/s about a
            // non-principal axis (below the 0.01 rad/s rails tolerance, so even a pointing vehicle could go on rails like this)
            // and warped one orbit. Torque-free motion keeps L = R·I·ω inertially and ½ω·Iω; a constant body-rate turn would
            // swing L around a cone (here by ~|I ω × ω|-sized amounts, tens of per cent).
            TestSimulation sim = TestSimulation.Earth();
            double r = TestBodies.EarthRadius + 400000;
            var blueprint = new VehicleBlueprint("Turned", new[]
            {
                TestParts.Root(0, "cyl-a"),
                new PartPlacement(1, "cyl-b", 0, "top", "bottom", new Vector3d(0, 0, -3), QuaternionD.AxisAngle(Vector3d.UnitX, System.Math.PI / 2)),
            }, new BlueprintStage[0]);
            var omega = new Vector3d(0.004, 0.003, 0.0045);
            VehicleState vehicle = sim.Factory.Create(blueprint, new VehiclePlacement(TestBodies.Earth,
                new StateVector(new Vector3d(r, 0, 0), new Vector3d(0, System.Math.Sqrt(TestBodies.EarthMu / r), 0)), QuaternionD.Identity, omega, Situation.Coasting));

            Matrix3d inertia = sim.Mass.Get(vehicle).Inertia;
            Vector3d l0 = vehicle.Attitude.Rotate(inertia * vehicle.AngularVelocity);
            double e0 = 0.5 * Vector3d.Dot(vehicle.AngularVelocity, inertia * vehicle.AngularVelocity);

            sim.Clock.RequestWarpRate(1000);
            while (sim.Universe.Time < 5500)
            {
                sim.Coordinator.Advance(1.0 / 60.0);
            }

            Assert.That(vehicle.Situation, Is.EqualTo(Situation.Coasting));
            Vector3d l1 = vehicle.Attitude.Rotate(inertia * vehicle.AngularVelocity);
            double e1 = 0.5 * Vector3d.Dot(vehicle.AngularVelocity, inertia * vehicle.AngularVelocity);
            TestContext.WriteLine($"|ΔL|/|L| {Vector3d.Distance(l1, l0) / l0.Magnitude:E2}, ΔE/E {(e1 - e0) / e0:E2}, ω {vehicle.AngularVelocity}");
            Assert.That(Vector3d.Distance(l1, l0) / l0.Magnitude, Is.LessThan(1e-6), "inertial angular momentum kept");
            Assert.That(System.Math.Abs(e1 - e0) / e0, Is.LessThan(1e-6), "rotational energy kept");
        }
    }
}
