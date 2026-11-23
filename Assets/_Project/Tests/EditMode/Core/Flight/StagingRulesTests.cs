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

            // Inside the lock-out: max(1 s, spool 2 s + 0.5 s) after the ignition (a stage added to have something to fire).
            vehicle.Stages.Add(new[] { TestParts.Pod });
            next = sim.StagingRules.Next(vehicle.Id);
            Assert.That(next.Locked, Is.True);
            Assert.That(next.LockoutLeft, Is.EqualTo(TestParts.SpoolTime + 0.5).Within(2 * sim.Settings.FixedStep));
            Assert.That(next.LockoutStage, Is.EqualTo(2));
            int consumed = vehicle.Commands.LastStageRequestCount;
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
        public void A_separation_lockout_names_no_stage_spooling_once_the_last_ignitions_lockout_is_over()
        {
            // UX gate S6 should-fix 6 (RT 04: a jettison read "S4 CORE spooling" minutes after S4 lit): the lock-out is the separation's.
            (TestSimulation sim, VehicleState vehicle) = SpentFirstStage();
            sim.Input(vehicle, 0, AttitudeMode.StabilityAssist, Vector3d.Zero, vehicle.Commands.LastStageRequestCount);
            sim.Steps(1);
            sim.Press(vehicle, 0);
            sim.Steps(1);
            StagingNext next = sim.StagingRules.Next(vehicle.Id);
            Assert.That(next.Locked, Is.True, "the separation's minimum lock-out");
            Assert.That(next.LockoutStage, Is.EqualTo(-1), "not S1's ignition (activation 0)");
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
        public void A_press_that_would_drop_an_unlit_stage_with_propellant_arms_first_and_two_presses_in_the_window_drop_it()
        {
            // Gate B1, in transit or lunar orbit: LV-9's descent stage lit once for a correction, shut down (restartable) and nearly
            // full, throttle 0. Firing or not, a stage holding more than 1 % of usable propellant asks twice.
            TestSimulation sim = TestSimulation.Earth(TestLv9.Catalog());
            VehicleState vehicle = sim.Factory.Create(TestLv9.LanderStack(TestLv9.Catalog()), new VehiclePlacement(TestBodies.Earth,
                new Spatium.Core.Orbits.StateVector(new Vector3d(TestBodies.EarthRadius + 300e3, 0, 0), new Vector3d(0, 7700, 0)), QuaternionD.Identity,
                Vector3d.Zero, Situation.Flying));
            sim.Press(vehicle, 1);
            sim.StepUntil(() => !sim.StagingRules.Next(vehicle.Id).Locked, 400);
            Engine(vehicle, TestLv9.DescentEngine).Ignited = false;
            sim.Input(vehicle, 0, AttitudeMode.StabilityAssist, Vector3d.Zero, vehicle.Commands.LastStageRequestCount);
            sim.Steps(1);
            StagingNext next = sim.StagingRules.Next(vehicle.Id);
            Assert.That(next.Kind, Is.EqualTo(StagingKind.Separate));
            Assert.That(next.DroppedStage, Is.EqualTo(0));
            Assert.That(next.DroppedFiring, Is.False);
            Assert.That(next.DroppedPropellantFraction, Is.GreaterThan(0.99), "full");
            Assert.That(next.NeedsConfirm, Is.True, "a full stage, not firing, still asks twice");

            sim.Press(vehicle, 0);
            Assert.That(sim.Universe.Vehicles.Count, Is.EqualTo(1), "the first press only arms");
            Assert.That(sim.StagingRules.Next(vehicle.Id).ConfirmArmed, Is.True);
            Assert.That(sim.StagingRules.Next(vehicle.Id).ConfirmLeft, Is.EqualTo(StagingSettings.Default.ConfirmWindow).Within(2 * sim.Settings.FixedStep));
            sim.Steps((int)((StagingSettings.Default.ConfirmWindow + 0.1) / sim.Settings.FixedStep));
            Assert.That(sim.StagingRules.Next(vehicle.Id).ConfirmArmed, Is.False, "the arm lapses after 2 s");
            Assert.That(sim.Universe.Vehicles.Count, Is.EqualTo(1), "and nothing dropped");

            sim.Press(vehicle, 0);
            sim.Press(vehicle, 0);
            Assert.That(sim.Universe.Vehicles.Count, Is.EqualTo(2), "dropping it on purpose: two presses inside the window");
            Assert.That(Engine(vehicle, TestLv9.ReturnEngine).Ignited, Is.False, "at throttle 0 nothing lights with it");
        }

        [Test]
        public void A_pair_that_would_drop_a_stage_with_propellant_asks_twice_and_a_spent_stage_s_pair_stays_one_press()
        {
            // Gate B1: a burning, full S1 with thrust commanded is offered as a pair (drop S1, ignite S2) but asks twice; the spent case is
            // the first test's one press.
            TestSimulation sim = TestSimulation.FreeSpace();
            VehicleState vehicle = sim.SpawnFlying(SplitStaging());
            sim.Press(vehicle, 1);
            sim.StepUntil(() => !sim.StagingRules.Next(vehicle.Id).Locked, 200);
            StagingNext next = sim.StagingRules.Next(vehicle.Id);
            Assert.That(next.Kind, Is.EqualTo(StagingKind.Pair));
            Assert.That(next.NeedsConfirm, Is.True);
            sim.Press(vehicle, 1);
            Assert.That(sim.Universe.Vehicles.Count, Is.EqualTo(1), "armed only");
            sim.Press(vehicle, 1);
            Assert.That(sim.Universe.Vehicles.Count, Is.EqualTo(2), "the second press drops it");
            sim.Steps(1);
            Assert.That(Engine(vehicle, TestParts.EngineS2).Ignited, Is.True, "and lights the next as the pair it is");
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

        [Test]
        public void A_landed_two_stage_stack_lifts_off_with_one_request_ignite_then_release()
        {
            // LV-9's lander stack standing on the Moon, the descent engine shut down after landing (as DESCENT leaves it).
            TestSimulation sim = TestSimulation.OverTerrain(TestSimulation.FlatGround(), TestLv9.Catalog());
            var site = new Spatium.Core.Bodies.GeodeticCoordinate(0.0, 0.4, 0.0);
            VehicleState stack = TestLander.Place(sim, TestLv9.LanderStack(TestLv9.Catalog()), TestBodies.Moon, site, QuaternionD.Identity, 20.0, Vector3d.Zero);
            stack.CurrentStage = 1;
            Engine(stack, TestLv9.DescentEngine).Ignitions = 1;
            Vector3d up = sim.Frames.SurfacePosition(TestBodies.Moon, site, sim.Universe.Time).Normalized;
            for (int i = 0; i < 20000 && stack.Situation != Situation.Landed; i++)
            {
                // Lowered gently: at most 1 m/s down relative to the ground until it stands on its legs.
                Vector3d ground = sim.Frames.RotationVelocityAt(TestBodies.Moon, stack.Position);
                double sink = Vector3d.Dot(stack.Velocity - ground, up);
                if (sink < -1.0)
                {
                    stack.Velocity -= up * (sink + 1.0);
                }

                sim.Input(stack, 0, AttitudeMode.StabilityAssist, Vector3d.Zero, stack.Commands.LastStageRequestCount);
                sim.Steps(1);
            }

            Assert.That(stack.Situation, Is.EqualTo(Situation.Landed));
            sim.Input(stack, 0, AttitudeMode.StabilityAssist, Vector3d.Zero, stack.Commands.LastStageRequestCount);
            sim.Steps(1);
            StagingNext next = sim.StagingRules.Next(stack.Id);
            Assert.That(next.Kind, Is.EqualTo(StagingKind.LiftOff));
            Assert.That(next.IgniteStage, Is.EqualTo(2));
            Assert.That(next.DroppedStage, Is.EqualTo(0));

            double start = Vector3d.Dot(stack.Position, up);
            sim.Press(stack, 1);
            Assert.That(Engine(stack, TestLv9.ReturnEngine).Ignited, Is.True, "the return engine lit first, the descent stage still attached");
            Assert.That(sim.Universe.Vehicles.Count, Is.EqualTo(1));
            double lowest = start, descentThrust = 0;
            EngineModuleState descentEngine = Engine(stack, TestLv9.DescentEngine);
            for (int i = 0; i < (int)(5.0 / sim.Settings.FixedStep); i++)
            {
                sim.Input(stack, 1, AttitudeMode.StabilityAssist, Vector3d.Zero, stack.Commands.LastStageRequestCount);
                sim.Steps(1);
                lowest = System.Math.Min(lowest, Vector3d.Dot(stack.Position, up));
                descentThrust = System.Math.Max(descentThrust, descentEngine.CurrentThrust);
            }

            // Only the return engine lights (S5 T9 review A9): the descent engine, restartable and shut down after landing, is held off
            // while its stage is being released — the full throttle the departing stage gets never relights it.
            Assert.That(descentThrust, Is.Zero, "the descent engine never fired at lift-off");
            Assert.That(descentEngine.Ignitions, Is.EqualTo(1), "no restart used on the descent engine");
            Assert.That(sim.Universe.Vehicles.Count, Is.EqualTo(2), "the descent stage released by itself");
            VehicleState descent = sim.Universe.Vehicles[1];
            Assert.That(descent.IndexOfPart(TestLv9.Lander), Is.GreaterThanOrEqualTo(0));
            Assert.That(descent.Situation, Is.EqualTo(Situation.Landed), "the lower stage stays landed");
            Assert.That(lowest, Is.GreaterThan(start - 0.05), "the upper stage never falls back");
            Assert.That(Vector3d.Dot(stack.Position, up) - start, Is.GreaterThan(5.0), "and climbs");
            Assert.That(stack.StructuralBreaks + descent.StructuralBreaks, Is.Zero, "no structural break");
            Assert.That(stack.CurrentStage, Is.EqualTo(3), "release and the (already lit) ignition both taken");
        }

        [Test]
        public void While_a_lift_off_waits_on_its_release_the_return_stage_reads_as_if_the_descent_stage_were_gone()
        {
            // UX gate B5: the lift-off frame read `S11 RETURN 29% 1 079 m/s`, one second later 99 % / 3 403. Until the release fires, the
            // stage left on the ground is listed below with its propellant and no Δv, and the return stage's figures are those it has once
            // the descent stage is gone.
            TestSimulation sim = TestSimulation.OverTerrain(TestSimulation.FlatGround(), TestLv9.Catalog());
            VehicleState stack = Landed(sim);
            sim.Press(stack, 1);
            Assert.That(sim.StagingRules.Next(stack.Id).ReleasePending, Is.True, "lit, the release waiting on the thrust");
            var rows = new StageSummary[8];
            int count = sim.Stages.Compute(stack.Id, rows);
            Assert.That(count, Is.GreaterThanOrEqualTo(2));
            Assert.That(rows[0].Activation, Is.EqualTo(0), "the descent stage, left behind, listed first (below)");
            Assert.That(rows[0].DeltaV, Is.Zero);
            Assert.That(rows[0].CanFire, Is.False, "not counted in the total");
            Assert.That(rows[1].Activation, Is.EqualTo(2), "the return stage");
            double pending = rows[1].DeltaV, pendingFraction = rows[1].PropellantFraction;

            sim.StepUntil(() => sim.Universe.Vehicles.Count == 2, (int)(10.0 / sim.Settings.FixedStep));
            count = sim.Stages.Compute(stack.Id, rows);
            Assert.That(rows[0].Activation, Is.EqualTo(2), "released: the return stage alone");
            Assert.That(pending, Is.EqualTo(rows[0].DeltaV).Within(0.01 * rows[0].DeltaV), "the same Δv before and after the release (± the spool's burn)");
            Assert.That(pendingFraction, Is.EqualTo(rows[0].PropellantFraction).Within(0.01));
        }

        [Test]
        public void A_lift_off_left_at_throttle_zero_is_called_off_by_the_next_press()
        {
            TestSimulation sim = TestSimulation.OverTerrain(TestSimulation.FlatGround(), TestLv9.Catalog());
            VehicleState stack = Landed(sim);
            sim.Press(stack, 0);
            Assert.That(Engine(stack, TestLv9.ReturnEngine).Ignited, Is.True, "lit ahead, waiting at zero throttle");
            Assert.That(sim.StagingRules.Next(stack.Id).ReleasePending, Is.True);
            sim.Steps((int)(3.0 / sim.Settings.FixedStep));
            Assert.That(sim.Universe.Vehicles.Count, Is.EqualTo(1), "nothing released without thrust");

            sim.Press(stack, 0);
            Assert.That(Engine(stack, TestLv9.ReturnEngine).Ignited, Is.False, "called off: the engine shut down");
            Assert.That(sim.StagingRules.Next(stack.Id).Kind, Is.EqualTo(StagingKind.LiftOff), "and the lift-off is offered again");
            Assert.That(stack.Situation, Is.EqualTo(Situation.Landed));
        }

        [Test]
        public void A_parachute_set_is_never_the_pilots_next_stage()
        {
            // LV-9 with every activation but the last fired (UX return-and-entry §3: chutes are flown on their own key, never by SPACE).
            TestSimulation sim = TestSimulation.Earth(TestLv9.Catalog());
            VehicleState lv9 = sim.Factory.Create(TestLv9.Lv9(TestLv9.Catalog()), new VehiclePlacement(TestBodies.Earth,
                new Spatium.Core.Orbits.StateVector(new Vector3d(TestBodies.EarthRadius + 300e3, 0, 0), new Vector3d(0, 7700, 0)), QuaternionD.Identity,
                Vector3d.Zero, Situation.Flying));
            lv9.CurrentStage = lv9.Stages.Count - 1;
            sim.Input(lv9, 0, AttitudeMode.StabilityAssist, Vector3d.Zero, lv9.Commands.LastStageRequestCount);
            sim.Steps(1);
            Assert.That(sim.StagingRules.Next(lv9.Id).Kind, Is.EqualTo(StagingKind.None), "no prompt for the chutes");
            sim.Press(lv9, 0);
            Assert.That(lv9.CurrentStage, Is.EqualTo(lv9.Stages.Count - 1), "SPACE does not deploy them");
        }

        /// <summary>LV-9's lander stack lowered onto the flat Moon until it stands on its legs, the descent engine shut down as DESCENT leaves it.</summary>
        static VehicleState Landed(TestSimulation sim)
        {
            var site = new Spatium.Core.Bodies.GeodeticCoordinate(0.0, 0.4, 0.0);
            VehicleState stack = TestLander.Place(sim, TestLv9.LanderStack(TestLv9.Catalog()), TestBodies.Moon, site, QuaternionD.Identity, 20.0, Vector3d.Zero);
            stack.CurrentStage = 1;
            Engine(stack, TestLv9.DescentEngine).Ignitions = 1;
            Vector3d up = sim.Frames.SurfacePosition(TestBodies.Moon, site, sim.Universe.Time).Normalized;
            for (int i = 0; i < 20000 && stack.Situation != Situation.Landed; i++)
            {
                Vector3d ground = sim.Frames.RotationVelocityAt(TestBodies.Moon, stack.Position);
                double sink = Vector3d.Dot(stack.Velocity - ground, up);
                if (sink < -1.0)
                {
                    stack.Velocity -= up * (sink + 1.0);
                }

                sim.Input(stack, 0, AttitudeMode.StabilityAssist, Vector3d.Zero, stack.Commands.LastStageRequestCount);
                sim.Steps(1);
            }

            return stack;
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
