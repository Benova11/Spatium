using NUnit.Framework;
using Spatium.Core.Flight;
using Spatium.Core.Math;
using Spatium.Core.Vehicles;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Core.Flight
{
    /// <summary>
    /// The staging rules (UX return-and-entry §3; <see cref="StagingRules"/>): the staging pair with thrust commanded, one thing per
    /// press at throttle 0, the lock-out, confirm-to-drop a firing stage, and the program exemption. The vehicle is the two-stage test
    /// rocket with its staging split as LV-9's TLI is: S1 lights (0), the decoupler drops it (1), the 2 s-spool upper engine lights (2).
    /// </summary>
    public sealed class StagingRulesTests
    {
        static VehicleBlueprint SplitStaging() => new VehicleBlueprint("Split", new[]
        {
            TestParts.Root(TestParts.Pod, "pod"),
            TestParts.Below(TestParts.TankS2, "tank-s2", TestParts.Pod, -3.0),
            TestParts.Below(TestParts.EngineS2, "engine-spool", TestParts.TankS2, -6.0),
            TestParts.Below(TestParts.Decoupler, "decoupler", TestParts.EngineS2, -7.25),
            TestParts.Below(TestParts.TankS1, "tank-s1", TestParts.Decoupler, -12.5),
            TestParts.Below(TestParts.EngineS1, "engine-s1", TestParts.TankS1, -18.5),
        }, new[]
        {
            new BlueprintStage(new[] { TestParts.EngineS1 }), new BlueprintStage(new[] { TestParts.Decoupler }), new BlueprintStage(new[] { TestParts.EngineS2 }),
        });

        /// <summary>S1 lit at full throttle and run dry (its tanks emptied): the TLI's position when EXEC waits in STAGE.</summary>
        static (TestSimulation, VehicleState) SpentFirstStage()
        {
            TestSimulation sim = TestSimulation.FreeSpace();
            VehicleState vehicle = sim.SpawnFlying(SplitStaging());
            sim.Press(vehicle, 1);
            foreach (TankModuleState tank in Tanks(vehicle, TestParts.TankS1))
            {
                tank.Amount = 1e-3;
            }

            sim.StepUntil(() => !Engine(vehicle, TestParts.EngineS1).Ignited, 200);
            sim.StepUntil(() => !sim.StagingRules.Next(vehicle.Id).Locked, 200);
            return (sim, vehicle);
        }

        [Test]
        public void With_thrust_commanded_one_press_drops_the_spent_stage_and_lights_the_next_and_a_second_press_in_the_lockout_does_nothing()
        {
            (TestSimulation sim, VehicleState vehicle) = SpentFirstStage();
            sim.Input(vehicle, 1, AttitudeMode.StabilityAssist, Vector3d.Zero, vehicle.Commands.LastStageRequestCount);
            sim.Steps(1);
            StagingNext next = sim.StagingRules.Next(vehicle.Id);
            Assert.That(next.Kind, Is.EqualTo(StagingKind.Pair));
            Assert.That(next.DroppedStage, Is.EqualTo(0));
            Assert.That(next.IgniteStage, Is.EqualTo(2));
            Assert.That(next.NeedsConfirm, Is.False, "the dropped stage is spent");

            sim.Press(vehicle, 1);
            Assert.That(sim.Universe.Vehicles.Count, Is.EqualTo(2), "separated");
            sim.Steps(1);
            Assert.That(Engine(vehicle, TestParts.EngineS2).Ignited, Is.True, "lit by the same press");
            Assert.That(vehicle.CurrentStage, Is.EqualTo(3));

            // Inside the lock-out: max(1 s, spool 2 s + 0.5 s) after the ignition.
            next = sim.StagingRules.Next(vehicle.Id);
            Assert.That(next.Locked, Is.True);
            Assert.That(next.LockoutLeft, Is.EqualTo(TestParts.SpoolTime + 0.5).Within(2 * sim.Settings.FixedStep));
            Assert.That(next.LockoutStage, Is.EqualTo(2));
            int consumed = vehicle.Commands.LastStageRequestCount;
            vehicle.Stages.Add(new[] { TestParts.Pod });
            sim.Input(vehicle, 1, AttitudeMode.StabilityAssist, Vector3d.Zero, consumed + 1);
            sim.Steps(1);
            Assert.That(vehicle.CurrentStage, Is.EqualTo(3), "the press inside the lock-out did nothing");
            Assert.That(vehicle.Commands.LastStageRequestCount, Is.EqualTo(consumed + 1), "and is consumed: it never fires later");
            sim.Steps((int)(3.0 / sim.Settings.FixedStep));
            Assert.That(vehicle.CurrentStage, Is.EqualTo(3));
        }

        [Test]
        public void With_the_throttle_at_zero_one_press_does_one_thing()
        {
            (TestSimulation sim, VehicleState vehicle) = SpentFirstStage();
            sim.Input(vehicle, 0, AttitudeMode.StabilityAssist, Vector3d.Zero, vehicle.Commands.LastStageRequestCount);
            sim.Steps(1);
            Assert.That(sim.StagingRules.Next(vehicle.Id).Kind, Is.EqualTo(StagingKind.Separate));

            sim.Press(vehicle, 0);
            sim.Steps(5);
            Assert.That(sim.Universe.Vehicles.Count, Is.EqualTo(2));
            Assert.That(Engine(vehicle, TestParts.EngineS2).Ignited, Is.False, "nothing lit");
            Assert.That(sim.StagingRules.Next(vehicle.Id).Kind, Is.EqualTo(StagingKind.Ignite));
            Assert.That(sim.StagingRules.Next(vehicle.Id).LockoutLeft, Is.LessThanOrEqualTo(StagingSettings.Default.MinimumLockout));

            sim.Press(vehicle, 0);
            Assert.That(Engine(vehicle, TestParts.EngineS2).Ignited, Is.True);
        }

        [Test]
        public void A_press_that_would_drop_a_firing_stage_with_propellant_only_arms_and_the_arm_expires()
        {
            // As in a powered descent: the stage below is burning with most of its propellant.
            TestSimulation sim = TestSimulation.FreeSpace();
            VehicleState vehicle = sim.SpawnFlying(SplitStaging());
            sim.Press(vehicle, 1);
            sim.StepUntil(() => !sim.StagingRules.Next(vehicle.Id).Locked, 200);
            StagingNext next = sim.StagingRules.Next(vehicle.Id);
            Assert.That(next.NeedsConfirm, Is.True);
            Assert.That(next.DroppedFiring, Is.True);
            Assert.That(next.DroppedDeltaV, Is.GreaterThan(1000.0));

            sim.Press(vehicle, 1);
            Assert.That(sim.Universe.Vehicles.Count, Is.EqualTo(1), "the first press only arms");
            Assert.That(sim.StagingRules.Next(vehicle.Id).ConfirmArmed, Is.True);

            sim.Steps((int)((StagingSettings.Default.ConfirmWindow + 0.1) / sim.Settings.FixedStep));
            Assert.That(sim.StagingRules.Next(vehicle.Id).ConfirmArmed, Is.False, "expired");
            Assert.That(sim.Universe.Vehicles.Count, Is.EqualTo(1), "and nothing dropped");

            sim.Press(vehicle, 1);
            Assert.That(sim.Universe.Vehicles.Count, Is.EqualTo(1), "after it lapses a press arms again");
            sim.Press(vehicle, 1);
            Assert.That(sim.Universe.Vehicles.Count, Is.EqualTo(2), "the second press within the window drops it");
        }

        [Test]
        public void A_programs_own_staging_is_exempt_from_the_lockout()
        {
            TestSimulation sim = TestSimulation.FreeSpace();
            VehicleState vehicle = sim.SpawnFlying(SplitStaging());
            sim.ProgramInput(vehicle, 1, AttitudeMode.StabilityAssist, Vector3d.Zero, 1);
            sim.Steps(1);
            sim.ProgramInput(vehicle, 1, AttitudeMode.StabilityAssist, Vector3d.Zero, 2);
            sim.Steps(1);
            Assert.That(vehicle.CurrentStage, Is.EqualTo(2), "one activation per step, no lock-out, no confirm");
            Assert.That(sim.Universe.Vehicles.Count, Is.EqualTo(2));
        }

        static EngineModuleState Engine(VehicleState vehicle, int part)
        {
            foreach (IPartModuleState module in vehicle.Parts[vehicle.IndexOfPart(part)].Modules)
            {
                if (module is EngineModuleState engine)
                {
                    return engine;
                }
            }

            return null;
        }

        static System.Collections.Generic.IEnumerable<TankModuleState> Tanks(VehicleState vehicle, int part)
        {
            foreach (IPartModuleState module in vehicle.Parts[vehicle.IndexOfPart(part)].Modules)
            {
                if (module is TankModuleState tank)
                {
                    yield return tank;
                }
            }
        }
    }
}
