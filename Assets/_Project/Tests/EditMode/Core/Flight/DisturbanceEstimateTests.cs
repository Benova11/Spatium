using NUnit.Framework;
using Spatium.Core.Bodies;
using Spatium.Core.Flight;
using Spatium.Core.Math;
using Spatium.Core.Vehicles;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Core.Flight
{
    /// <summary>
    /// The attitude loop's disturbance estimate (S5 T9, review C4/C5) is a free-flight quantity: the ground's reaction to a held attitude is
    /// not a disturbance to counter (on the pad or legs it would integrate to full authority and kick at release), and a staging's change of
    /// inertia and its separation impulse are not one either. Asserted against what each case must be: no estimate at all while supported, a
    /// fresh one from zero at the release; none read from the separation step.
    /// </summary>
    public sealed class DisturbanceEstimateTests
    {
        const double Degrees = MathD.DegreesToRadians;

        /// <summary>
        /// LV-9's lander stack on a 5° slope holding the local vertical for 60 s (its stance is 5° off it: the error is pushed into the legs),
        /// then lifting off. No estimate forms on the ground; at the release it starts from zero, and in the first second it stays under half
        /// the available torque (a wound-up estimate would stand at the full authority).
        /// </summary>
        [Test]
        public void A_lander_holding_vertical_on_a_slope_lifts_off_without_a_carried_estimate()
        {
            var site = new GeodeticCoordinate(0.0, 0.4, 0.0);
            PartCatalog parts = TestLv9.Catalog();
            TestSimulation sim = TestSimulation.OverTerrain(new PlaneTerrain(TestBodies.Moon, TestBodies.MoonRadius, site, 5 * Degrees), parts);
            VehicleState stack = TestLander.Place(sim, TestLv9.LanderStack(parts), TestBodies.Moon, site, QuaternionD.AxisAngle(Vector3d.UnitY, 5 * Degrees), 20.0,
                Vector3d.Zero);
            stack.CurrentStage = 1;
            Vector3d up = sim.Frames.SurfacePosition(TestBodies.Moon, site, sim.Universe.Time).Normalized;
            for (int i = 0; i < 20000 && stack.Situation != Situation.Landed; i++)
            {
                // Lowered gently, as the lift-off tests do: at most 1 m/s down until it stands on its legs.
                double sink = Vector3d.Dot(stack.Velocity - sim.Frames.RotationVelocityAt(TestBodies.Moon, stack.Position), up);
                stack.Velocity -= sink < -1.0 ? up * (sink + 1.0) : Vector3d.Zero;
                sim.Input(stack, 0, AttitudeMode.Free, Vector3d.Zero, stack.Commands.LastStageRequestCount);
                sim.Steps(1);
            }

            Assert.That(stack.Situation, Is.EqualTo(Situation.Landed), $"settled on the slope ({stack.Touchdown.LastReport?.Outcome})");

            double largestOnGround = 0;
            for (int i = 0; i < 3000; i++)
            {
                sim.Input(stack, 0, AttitudeMode.HoldDirection, up, stack.Commands.LastStageRequestCount);
                sim.Steps(1);
                largestOnGround = System.Math.Max(largestOnGround, stack.Commands.Disturbance.Torque.Magnitude);
            }

            Assert.That(largestOnGround, Is.Zero, "no estimate while the legs carry the vehicle");
            sim.Press(stack, 1, AttitudeMode.HoldDirection);
            for (int i = 0; i < 1000 && !(sim.Universe.Vehicles.Count == 2 && !stack.Touchdown.Touching && stack.Situation == Situation.Flying); i++)
            {
                sim.Input(stack, 1, AttitudeMode.HoldDirection, up, stack.Commands.LastStageRequestCount);
                sim.Steps(1);
            }

            Assert.That(sim.Universe.Vehicles.Count, Is.EqualTo(2), $"released ({stack.Situation}, stage {stack.CurrentStage})");
            Assert.That(stack.Situation, Is.EqualTo(Situation.Flying), "and off the ground");
            Assert.That(stack.Commands.Disturbance.Torque.Magnitude, Is.Zero, "nothing carried from the ground into free flight");

            double available = sim.Actuators.AvailableTorque(stack, sim.Mass.Get(stack)).Magnitude, largest = 0;
            for (int i = 0; i < 50; i++)
            {
                sim.Input(stack, 1, AttitudeMode.HoldDirection, up, stack.Commands.LastStageRequestCount);
                sim.Steps(1);
                largest = System.Math.Max(largest, stack.Commands.Disturbance.Torque.Magnitude);
            }

            TestContext.WriteLine($"first second after release: estimate ≤ {largest:F0} N·m of {available:F0} N·m available");
            Assert.That(stack.Commands.Disturbance.NextStep, Is.GreaterThan(0), "the estimate runs in free flight");
            Assert.That(largest, Is.LessThan(0.5 * available), "the estimate starts afresh at the release");
        }

        /// <summary>
        /// The return stack holding its attitude actively in free space jettisons the service stage (the heat shield's separation): the
        /// capsule's estimate restarts at the new part set — the separation's impulse and the inertia jump are not read as a disturbance —
        /// and with no torque acting in vacuum it stays at zero to within a few N·m.
        /// </summary>
        [Test]
        public void A_staging_mid_hold_gives_no_spurious_disturbance()
        {
            PartCatalog parts = TestLv9.Catalog();
            TestSimulation sim = TestSimulation.Earth(parts);
            double r = TestBodies.EarthRadius + 400e3;
            VehicleState stack = sim.Factory.Create(TestLv9.ReturnStack(parts), new VehiclePlacement(TestBodies.Earth,
                new Spatium.Core.Orbits.StateVector(new Vector3d(r, 0, 0), new Vector3d(0, System.Math.Sqrt(TestBodies.EarthMu / r), 0)), QuaternionD.Identity,
                new Vector3d(0.002, 0, 0), Situation.Flying));
            for (int i = 0; i < 500; i++)
            {
                Hold(sim, stack, 0);
                sim.Steps(1);
            }

            int revision = stack.PartSetRevision;
            Hold(sim, stack, 1);
            sim.Steps(1);
            Assert.That(stack.PartSetRevision, Is.Not.EqualTo(revision), "the service stage jettisoned");
            double largest = 0;
            for (int i = 0; i < 100; i++)
            {
                Hold(sim, stack, 1);
                sim.Steps(1);
                largest = System.Math.Max(largest, stack.Commands.Disturbance.Torque.Magnitude);
            }

            TestContext.WriteLine($"after the separation: estimate ≤ {largest:E2} N·m");
            Assert.That(stack.Situation, Is.EqualTo(Situation.Flying), "held off rails");
            Assert.That(stack.Commands.Disturbance.NextStep, Is.GreaterThan(0), "the estimate runs");
            Assert.That(largest, Is.LessThan(5.0), "no disturbance read from the separation (vacuum: nothing acts)");
        }

        /// <summary>Stability assist held actively (off rails), with <paramref name="stages"/> program stage requests.</summary>
        static void Hold(TestSimulation sim, VehicleState vehicle, int stages) =>
            sim.Inputs.Write(vehicle.Id, new ControlInput(0, 0, 0, 0, AttitudeMode.StabilityAssist, Vector3d.Zero, stages).StagedByProgram().HoldingActively());
    }
}
