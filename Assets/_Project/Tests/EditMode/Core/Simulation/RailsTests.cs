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
            sim.Input(upper, 1, AttitudeMode.StabilityAssist, Vector3d.Zero, 1);
            sim.Steps(1);
            sim.Input(upper, 1, AttitudeMode.StabilityAssist, Vector3d.Zero, 2);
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
            Assert.That(sim.Events.Destroyed.Count, Is.EqualTo(1));
            Assert.That(sim.Events.Destroyed[0].Vehicle, Is.EqualTo(spent.Id));
            Assert.That(sim.Events.Destroyed[0].ImpactSpeed, Is.GreaterThan(1000));
            Assert.That(upper.Situation, Is.Not.EqualTo(Situation.Destroyed), "the upper stage flies on");
            Assert.That(sim.Orbits.TryGet(upper.Id, out OrbitReadout readout), Is.True);
            Assert.That(readout.Local.Altitude, Is.GreaterThan(200000));
            TestContext.WriteLine($"spent stage destroyed at t = {sim.Events.Destroyed[0].Time:F1} s at {sim.Events.Destroyed[0].ImpactSpeed:F0} m/s; " +
                                  $"upper stage at {readout.Local.Altitude / 1000:F0} km, {upper.Situation}");
        }
    }
}
