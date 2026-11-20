using NUnit.Framework;
using Spatium.Core.Flight;
using Spatium.Core.Math;
using Spatium.Core.Vehicles;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Core.Vehicles
{
    /// <summary>Per-stage Δv and burn time against the rocket equation, worked by hand from the test parts.</summary>
    public sealed class StageStackTests
    {
        const double G0 = 9.80665;

        // The two-stage stack, all tanks full (TestParts constants).
        const double Upper = TestParts.PodMass + TestParts.TankS2Dry + TestParts.EngineS2Dry;
        const double UpperPropellant = TestParts.TankS2Lox + TestParts.TankS2Rp1;
        const double Lower = TestParts.DecouplerDry + TestParts.TankS1Dry + TestParts.EngineS1Dry + TestParts.ClampDry;
        const double LowerPropellant = TestParts.TankS1Lox + TestParts.TankS1Rp1;

        static StageStack StackFor(TestSimulation sim) => new StageStack(sim.Universe, sim.Parts, sim.Topology);

        [Test]
        public void Two_stage_vehicle_on_the_pad_has_both_stages_by_the_rocket_equation()
        {
            TestSimulation sim = TestSimulation.FreeSpace();
            VehicleState vehicle = sim.Spawn(TestParts.TwoStage(), Vector3d.Zero, Vector3d.Zero, QuaternionD.Identity, Situation.Prelaunch);
            var stages = new StageSummary[4];

            int count = StackFor(sim).Compute(vehicle.Id, stages);

            Assert.That(count, Is.EqualTo(2));

            // S1 lifts everything and burns the lower tanks (mixture 0.7 matches the tanks, so both empty together).
            double m0 = Upper + UpperPropellant + Lower + LowerPropellant;
            double expectedS1 = TestParts.EngineS1IspVac * G0 * System.Math.Log(m0 / (m0 - LowerPropellant));
            double flowS1 = TestParts.EngineS1Thrust / (TestParts.EngineS1IspVac * G0);
            Assert.That(stages[0].Activation, Is.EqualTo(0));
            Assert.That(stages[0].Burning, Is.False);
            Assert.That(stages[0].DeltaV, Is.EqualTo(expectedS1).Within(1e-6));
            Assert.That(stages[0].BurnTime, Is.EqualTo(LowerPropellant / flowS1).Within(1e-6));
            Assert.That(stages[0].PropellantFraction, Is.EqualTo(1.0).Within(1e-12));

            // S2 lights after the decoupler drops the lower stage, and carries only the upper stage.
            double m2 = Upper + UpperPropellant;
            double expectedS2 = TestParts.EngineS2IspVac * G0 * System.Math.Log(m2 / (m2 - UpperPropellant));
            Assert.That(stages[1].Activation, Is.EqualTo(1));
            Assert.That(stages[1].DeltaV, Is.EqualTo(expectedS2).Within(1e-6));
            Assert.That(stages[1].EngineName, Is.EqualTo("Upper engine"));
        }

        [Test]
        public void A_burning_stage_comes_first_and_counts_only_what_is_left()
        {
            TestSimulation sim = TestSimulation.FreeSpace();
            VehicleState vehicle = sim.SpawnFlying(TestParts.SingleStage());
            sim.Input(vehicle, 1, AttitudeMode.Free, Vector3d.Zero, 1);
            sim.Steps(100);
            var stages = new StageSummary[2];

            int count = StackFor(sim).Compute(vehicle.Id, stages);

            Assert.That(count, Is.EqualTo(1));
            Assert.That(stages[0].Burning, Is.True);
            double left = 0;
            foreach (PartState part in vehicle.Parts)
            {
                foreach (IPartModuleState module in part.Modules)
                {
                    if (module is TankModuleState tank)
                    {
                        left += tank.Amount;
                    }
                }
            }

            double mass = Upper + left;
            double expected = TestParts.EngineS2IspVac * G0 * System.Math.Log(mass / (mass - left));
            Assert.That(stages[0].DeltaV, Is.EqualTo(expected).Within(1e-6));
            Assert.That(stages[0].PropellantFraction, Is.EqualTo(left / UpperPropellant).Within(1e-9));
        }
    }
}
