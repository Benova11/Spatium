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

        /// <summary>
        /// LV-1's upper stack (adapter, payload, fairing, upper tank, vacuum engine; S1 ignites, S2 jettisons the fairing).
        /// Before the burn is lit, the fairing that goes in it is not carried: the stage weighs the stack less the fairing. Once
        /// lit with the fairing still attached, the fairing is carried — an honest figure for a pilot who has not dropped it.
        /// </summary>
        [Test]
        public void A_fairing_jettisoned_in_a_burn_is_left_out_only_while_the_burn_is_unlit()
        {
            var keep = new System.Collections.Generic.HashSet<int>
            {
                TestVehicles.Lv1Adapter, TestVehicles.Lv1Fairing, TestVehicles.Lv1UpperTank, TestVehicles.Lv1UpperEngine, TestVehicles.Lv1PayloadId,
            };
            var parts = new System.Collections.Generic.List<PartPlacement>();
            foreach (PartPlacement p in TestVehicles.Lv1().Parts)
            {
                if (keep.Contains(p.InstanceId))
                {
                    parts.Add(p);
                }
            }

            var upper = new VehicleBlueprint("LV-1 upper", parts, new[]
            {
                new BlueprintStage(new[] { TestVehicles.Lv1UpperEngine }), new BlueprintStage(new[] { TestVehicles.Lv1Fairing }),
            });
            TestSimulation sim = TestSimulation.FreeSpace();
            VehicleState vehicle = sim.SpawnFlying(upper);
            double whole = sim.Mass.Get(vehicle).Mass;
            var stages = new StageSummary[2];

            Assert.That(StackFor(sim).Compute(vehicle.Id, stages), Is.EqualTo(1));
            Assert.That(stages[0].MassAtIgnition, Is.EqualTo(whole - TestVehicles.Lv1FairingDry).Within(1e-6), "unlit: the fairing goes in the burn");

            sim.Staging.ActivateNextStage(sim.Universe, vehicle);
            Assert.That(StackFor(sim).Compute(vehicle.Id, stages), Is.EqualTo(1));
            Assert.That(stages[0].Burning, Is.True);
            Assert.That(stages[0].MassAtIgnition, Is.EqualTo(whole).Within(1e-6), "lit with the fairing on: it is carried");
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
        static double PropellantLeft(VehicleState vehicle)
        {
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

            return left;
        }

        /// <summary>
        /// After a commanded shutdown (throttle 0) with restarts left the stage is still there: Δv by the rocket equation on
        /// the propellant left, as if relit at full throttle, and the total is that stage.
        /// </summary>
        [Test]
        public void A_shut_down_engine_with_restarts_left_keeps_its_stage_and_its_rocket_equation_delta_v()
        {
            TestSimulation sim = TestSimulation.FreeSpace();
            VehicleState vehicle = sim.SpawnFlying(TestParts.SingleStage());
            sim.Input(vehicle, 1, AttitudeMode.Free, Vector3d.Zero, 1);
            sim.Steps(100);
            sim.Input(vehicle, 0, AttitudeMode.Free, Vector3d.Zero, 1);
            sim.Steps(10);
            var engine = (EngineModuleState)vehicle.Parts[vehicle.IndexOfPart(TestParts.EngineS2)].Modules[0];
            Assert.That(engine.Ignited || engine.FlamedOut, Is.False, "shut down");

            StageStack stack = StackFor(sim);
            var stages = new StageSummary[2];
            Assert.That(stack.Compute(vehicle.Id, stages), Is.EqualTo(1));
            double left = PropellantLeft(vehicle);
            double mass = Upper + left;
            double expected = TestParts.EngineS2IspVac * G0 * System.Math.Log(mass / (mass - left));
            Assert.That(stages[0].Condition, Is.EqualTo(StageEngineCondition.ShutDown));
            Assert.That(stages[0].Burning, Is.False);
            Assert.That(stages[0].RestartsLeft, Is.EqualTo(2), "two restarts, one light used");
            Assert.That(stages[0].DeltaV, Is.EqualTo(expected).Within(1e-6));
            Assert.That(stages[0].BurnTime, Is.EqualTo(left / (TestParts.EngineS2Thrust / (TestParts.EngineS2IspVac * G0))).Within(1e-6));
            Assert.That(stack.TotalDeltaV(vehicle.Id), Is.EqualTo(expected).Within(1e-6));
        }

        [Test]
        public void An_engine_shut_down_without_restarts_lists_its_stage_as_out_of_restarts_with_no_delta_v()
        {
            TestSimulation sim = TestSimulation.FreeSpace();
            VehicleState vehicle = sim.SpawnFlying(new VehicleBlueprint("No restarts", new[]
            {
                TestParts.Root(TestParts.Pod, "pod"),
                TestParts.Below(TestParts.TankS2, "tank-s2", TestParts.Pod, -3.0),
                TestParts.Below(TestParts.EngineS2, "engine-s1", TestParts.TankS2, -6.0),
            }, new[] { new BlueprintStage(new[] { TestParts.EngineS2 }) }));
            sim.Input(vehicle, 1, AttitudeMode.Free, Vector3d.Zero, 1);
            sim.Steps(10);
            sim.Input(vehicle, 0, AttitudeMode.Free, Vector3d.Zero, 1);
            sim.Steps(10);

            StageStack stack = StackFor(sim);
            var stages = new StageSummary[2];
            Assert.That(stack.Compute(vehicle.Id, stages), Is.EqualTo(1));
            Assert.That(stages[0].Condition, Is.EqualTo(StageEngineCondition.OutOfRestarts));
            Assert.That(stages[0].RestartsLeft, Is.EqualTo(0));
            Assert.That(stages[0].DeltaV, Is.EqualTo(0));
            Assert.That(stages[0].CanFire, Is.False);
            Assert.That(stack.TotalDeltaV(vehicle.Id), Is.EqualTo(0));
        }

        /// <summary>
        /// Gate-4 S6: a buffer of no length (or none yet) is grown like any other — doubling 0 never got there — and a vehicle with more
        /// stages than the first length is still read whole.
        /// </summary>
        [Test]
        public void A_stage_buffer_of_no_length_grows_until_every_stage_fits()
        {
            var stages = new StageSummary[StageBuffer.FirstLength + 3];
            for (int k = 0; k < stages.Length; k++)
            {
                stages[k] = new StageSummary(k, "engine", false, 1, 1000 + k, 60);
            }

            var stack = new FixedStageStack(stages);
            foreach (StageSummary[] start in new[] { System.Array.Empty<StageSummary>(), null, new StageSummary[1] })
            {
                StageSummary[] buffer = start;
                int count = StageBuffer.Fill(stack, new VehicleId(1), ref buffer);
                Assert.That(count, Is.EqualTo(stages.Length));
                Assert.That(buffer.Length, Is.GreaterThan(count));
                Assert.That(buffer[count - 1].DeltaV, Is.EqualTo(1000 + count - 1));
            }
        }
    }
}
