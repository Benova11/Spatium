using NUnit.Framework;
using Spatium.Core.Flight;
using Spatium.Core.Math;
using Spatium.Core.Simulation;
using Spatium.Core.Terrain;
using Spatium.Core.Vehicles;
using Spatium.Tests.EditMode.Core;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Sim
{
    /// <summary>
    /// The ENTRY program flying the as-built capsule from the interface (M5 brief §D, acceptance §H; category LongRun): 10.98 km/s inertial at
    /// 121.9 km heading north from the equator at 150° W over an all-water mask, ENTRY engaged at the interface (no recovery target: the
    /// nominal 2,500 km), flown to splashdown.
    /// <para><b>References.</b> The brief's guided numbers (7.6 / 5.2 / 9.1 g at −6.5 / −6.0 / −7.0°) are for β 728; the as-built capsule is
    /// β ≈ 611 with L/D 0.327 (T3 as built), the reference mission's data row of the brief's table — <b>7.6 g</b> nominal for β 611, L/D 0.30.
    /// The brief's sensitivity rows (β + 10 % → −0.2 g, L/D − 10 % → +0.1 g) put the as-built nominal at 7.6 ± 0.3 g, inside the
    /// acceptance's ±0.5. For −6.0° and −7.0° the brief's unit acceptance is the bound itself: peak ≤ 9.5 g. The miss is measured at
    /// splashdown on the full vehicle (the parachute descent included), so it is held to the LongRun's 5 km, not the point mass's 2 km at
    /// 1 km/s.</para>
    /// </summary>
    [Category("LongRun")]
    public sealed class GuidedEntryTests
    {
        const double Deg = MathD.DegreesToRadians, G0 = PhysicalConstants.StandardGravity, Speed = 10_980, Longitude = -150 * Deg;

        static EntryMission Engaged(double gamma, EntryGuidanceMode mode)
        {
            LongRunGate.RequireRequest();
            PartCatalog parts = TestLv9.Catalog();
            TestSimulation sim = TestSimulation.Earth(parts);
            sim.LandSea.Register(TestBodies.Earth, new LandSeaMask(8, 4, 67.5 * Deg, -157.5 * Deg, -45 * Deg, 45 * Deg, new byte[] { 0xFF, 0xFF, 0xFF, 0xFF }));
            var mission = new EntryMission(sim, TestLv9.CapsuleStack(parts), Speed, gamma * Deg, 0, Longitude);
            sim.Universe.ActiveVehicleId = mission.Vehicle.Id;
            sim.Inputs.TryRead(mission.Vehicle.Id, out ControlInput input);
            sim.Inputs.Write(mission.Vehicle.Id, input.WithEntryMode(mode).WithProgram(FlightProgramId.Entry));
            return mission;
        }

        static EntryMission Fly(double gamma, EntryGuidanceMode mode = EntryGuidanceMode.Guided)
        {
            EntryMission mission = Engaged(gamma, mode).Fly();
            // The capsule is down: SPLASHDOWN completes the program on the next step.
            for (int i = 0; i < 10 && mission.Vehicle.Program.Engaged; i++)
            {
                mission.Sim.Steps(1);
            }

            FlightProgramState program = mission.Vehicle.Program;
            TestContext.WriteLine($"γ {gamma}° {mode}: {program.Outcome}, miss {program.Report.Value1 / 1000:F2} km, peak {program.Report.Value2 / G0:F2} g");
            TestContext.WriteLine(mission.Report());
            return mission;
        }

        [Test]
        public void The_nominal_guided_entry_lands_on_its_target_within_the_g_acceptance()
        {
            EntryMission mission = Fly(-6.5);
            FlightProgramState program = mission.Vehicle.Program;
            Assert.That(program.Outcome, Is.EqualTo(ProgramOutcome.Completed), program.Refusal.ToString());
            Assert.That(mission.Vehicle.Situation, Is.EqualTo(Situation.Splashed));
            Assert.That(program.Report.Value1, Is.LessThanOrEqualTo(5000.0), "miss at splashdown (brief §D LongRun: within 5 km of the target)");
            Assert.That(mission.Vehicle.Entry.PeakAcceleration / G0, Is.EqualTo(7.6).Within(0.5), "peak g (RM β 611 row: 7.6)");
        }

        [TestCase(-6.0)]
        [TestCase(-7.0)]
        public void Shallow_and_steep_guided_entries_stay_inside_the_brief_bounds(double gamma)
        {
            EntryMission mission = Fly(gamma);
            FlightProgramState program = mission.Vehicle.Program;
            Assert.That(program.Outcome, Is.EqualTo(ProgramOutcome.Completed), program.Refusal.ToString());
            Assert.That(program.Report.Value1, Is.LessThanOrEqualTo(5000.0), "miss at splashdown ≤ 5 km (brief §D LongRun; its 2 km is the point mass at 1 km/s)");
            Assert.That(mission.Vehicle.Entry.PeakAcceleration / G0, Is.LessThanOrEqualTo(9.5), "peak ≤ 9.5 g (brief §D unit)");
        }

        /// <summary>
        /// SPIN (S5 T9, astrodynamics review A1/A2): a 20°/s body-axis roll averages the lift out over the ~60 s pulse, so the capsule pulls the
        /// lift-free floor — the astrodynamicist's L/D-0 reference at −6.5°, 14.6 ± 0.7 g — above the 12 g crew limit, as the mode states.
        /// </summary>
        [Test]
        public void The_spin_mode_pulls_the_lift_free_floor()
        {
            EntryMission mission = Fly(-6.5, EntryGuidanceMode.Spin);
            Assert.That(mission.Vehicle.Program.Outcome, Is.EqualTo(ProgramOutcome.Completed));
            Assert.That(mission.Vehicle.Entry.PeakAcceleration / G0, Is.EqualTo(14.6).Within(0.7), "L/D-0 reference (A1)");
        }

        /// <summary>
        /// BACKUP, the constant-bank EMS procedure (A2b): no target, survivable g — against the astrodynamicist's constant-65° references,
        /// 8.0 g at −6.5° (± 0.5) and 11.9 g at −7.0° (asserted ≤ 12 g, the crew limit).
        /// </summary>
        [Test]
        public void The_backup_mode_keeps_the_crew_under_twelve_g()
        {
            EntryMission nominal = Fly(-6.5, EntryGuidanceMode.Backup);
            EntryMission steep = Fly(-7.0, EntryGuidanceMode.Backup);
            Assert.That(nominal.Vehicle.Program.Outcome, Is.EqualTo(ProgramOutcome.Completed));
            Assert.That(steep.Vehicle.Program.Outcome, Is.EqualTo(ProgramOutcome.Completed));
            Assert.That(nominal.Vehicle.Entry.PeakAcceleration / G0, Is.EqualTo(8.0).Within(0.5), "−6.5°: the constant-65° reference");
            Assert.That(steep.Vehicle.Entry.PeakAcceleration / G0, Is.LessThanOrEqualTo(12.0), "−7.0°: under the crew limit");
        }

        /// <summary>
        /// Taking over at peak g and re-engaging 10 s later (S5 T9, review C6): the re-engage keeps the first run's aim, re-converges its
        /// estimates in CAPTURE and flies on — the splashdown still within 5 km of that aim, the peak g no more than 0.5 g over an uninterrupted
        /// run's.
        /// </summary>
        [Test]
        public void A_take_over_at_peak_g_and_a_re_engage_keep_the_aim()
        {
            EntryMission straight = Fly(-6.5);
            EntryMission mission = Engaged(-6.5, EntryGuidanceMode.Guided);
            TestSimulation sim = mission.Sim;
            VehicleState vehicle = mission.Vehicle;
            double previous = 0;
            sim.StepUntil(() =>
            {
                double now = vehicle.ProperAcceleration.Magnitude;
                bool past = now < previous && now > 5 * G0;
                previous = now;
                return past;
            }, 30000);
            EntryMemory before = vehicle.Program.Entry;
            sim.Inputs.TryRead(vehicle.Id, out ControlInput input);
            sim.Inputs.Write(vehicle.Id, input.WithBank(before.FlownBank).DisengagedByPilot());
            sim.Steps(1);
            Assert.That(vehicle.Program.Engaged, Is.False, "taken over");
            sim.Steps(499);
            sim.Inputs.TryRead(vehicle.Id, out input);
            sim.Inputs.Write(vehicle.Id, input.WithEntryMode(EntryGuidanceMode.Guided).WithProgram(FlightProgramId.Entry));
            sim.Steps(1);
            Assert.That(vehicle.Program.Entry.TargetLatitude, Is.EqualTo(before.TargetLatitude), "the aim kept");
            Assert.That(vehicle.Program.Entry.TargetLongitude, Is.EqualTo(before.TargetLongitude));
            mission.Fly();
            for (int i = 0; i < 10 && vehicle.Program.Engaged; i++)
            {
                sim.Steps(1);
            }

            TestContext.WriteLine($"re-engaged: {vehicle.Program.Outcome}, miss {vehicle.Program.Report.Value1 / 1000:F2} km, peak {vehicle.Entry.PeakAcceleration / G0:F2} g " +
                                  $"(straight {straight.Vehicle.Entry.PeakAcceleration / G0:F2} g)");
            Assert.That(vehicle.Program.Outcome, Is.EqualTo(ProgramOutcome.Completed));
            Assert.That(vehicle.Program.Report.Value1, Is.LessThanOrEqualTo(5000.0), "miss from the kept aim");
            Assert.That(vehicle.Entry.PeakAcceleration, Is.LessThanOrEqualTo(straight.Vehicle.Entry.PeakAcceleration + 0.5 * G0), "peak g not raised by more than 0.5 g");
        }

        /// <summary>
        /// MANUAL → GUIDED with the pilot's bank 180° from the guidance's (S5 T9, review C7): the bank flown never jumps — it moves at the bank
        /// rate (15°/s) until it has caught the guidance (a step of at most 0.3° at 50 Hz), never in one step.
        /// </summary>
        [Test]
        public void A_mode_switch_ramps_the_flown_bank_at_the_bank_rate()
        {
            EntryMission mission = Engaged(-6.5, EntryGuidanceMode.Guided);
            TestSimulation sim = mission.Sim;
            VehicleState vehicle = mission.Vehicle;
            sim.StepUntil(() => vehicle.Program.Entry.Phase == ProgramPhase.EntryGuided && vehicle.Entry.PeakAcceleration > 2 * G0, 30000);
            double rate = sim.EntrySettings.BankRate * sim.Settings.FixedStep;
            double opposite = MathD.WrapPi(vehicle.Program.Entry.BankCommand + System.Math.PI);
            double largest = 0, last = vehicle.Program.Entry.FlownBank;
            for (int i = 0; i < 1000; i++)
            {
                // The pilot's input, written every frame as the engine side writes it (BANK MAN at the opposite bank).
                sim.Inputs.TryRead(vehicle.Id, out ControlInput pilot);
                sim.Inputs.Write(vehicle.Id, pilot.WithEntryMode(EntryGuidanceMode.Manual).WithBank(opposite));
                sim.Steps(1);
                largest = System.Math.Max(largest, System.Math.Abs(MathD.WrapPi(vehicle.Program.Entry.FlownBank - last)));
                last = vehicle.Program.Entry.FlownBank;
            }

            Assert.That(System.Math.Abs(MathD.WrapPi(last - opposite)), Is.LessThan(1e-9), "MANUAL reached the pilot's bank");
            sim.Inputs.TryRead(vehicle.Id, out ControlInput input);
            sim.Inputs.Write(vehicle.Id, input.WithEntryMode(EntryGuidanceMode.Guided));
            int steps = 0;
            for (; steps < 2000 && !vehicle.Program.Entry.FollowingGuidance; steps++)
            {
                sim.Steps(1);
                largest = System.Math.Max(largest, System.Math.Abs(MathD.WrapPi(vehicle.Program.Entry.FlownBank - last)));
                last = vehicle.Program.Entry.FlownBank;
            }

            Assert.That(largest, Is.LessThanOrEqualTo(rate * (1 + 1e-9)), "no step of the flown bank beyond the bank rate");
            Assert.That(steps, Is.GreaterThan(100), "the switch back ramps over seconds (the guidance's own command moves meanwhile), not in a step");
            Assert.That(vehicle.Program.Entry.FollowingGuidance, Is.True, "GUIDED caught its command");
        }

        /// <summary>
        /// The guidance's cost is bounded by count, not by the clock (brief §D "Cost"): a solve at the interface takes ≤ 1 + 4 predictions of
        /// ≤ 1,200 RK4 steps. The wall time is reported, not asserted.
        /// </summary>
        [Test]
        public void A_solve_is_bounded_and_its_cost_is_reported()
        {
            LongRunGate.RequireRequest();
            TestSimulation sim = TestSimulation.Earth(TestLv9.Catalog());
            var start = new EntryModelState(TestBodies.Earth, TestBodies.EarthRadius + 80e3, 11000, -3 * Deg, 0, 0);
            EntrySolution solution = default;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            const int solves = 200;
            for (int i = 0; i < solves; i++)
            {
                solution = sim.EntryGuidance.Solve(in start, 611, 0.327, 2_000_000.0, 60 * Deg);
            }

            double each = watch.Elapsed.TotalMilliseconds / solves;
            TestContext.WriteLine($"one solve: {solution.Predictions} predictions, {solution.Steps} RK4 steps, {each:F3} ms wall " +
                                  $"({each / (solution.Steps * 4):F5} ms per derivative); one solve per second of flight = {each / (1.0 / sim.Settings.FixedStep):F4} ms per 0.02 s step");
            Assert.That(solution.Predictions, Is.LessThanOrEqualTo(1 + sim.EntrySettings.CorrectorIterations));
            Assert.That(solution.Steps, Is.LessThanOrEqualTo(solution.Predictions * sim.EntrySettings.MaxPredictorSteps));
        }

        /// <summary>
        /// The in-memory checkpoint across T2/T3 and T4 state (UX §12.1; S5 T4 item 6): snapshot at the interface with ENTRY engaged, 500 s of
        /// entry (heating, ablation, the guidance's memory and estimates, the parachutes, the mission record), restore, the same 500 s again:
        /// the universe bit-identical.
        /// </summary>
        [Test]
        public void A_checkpoint_replays_a_guided_entry_bit_for_bit()
        {
            EntryMission mission = Engaged(-6.5, EntryGuidanceMode.Guided);
            TestSimulation sim = mission.Sim;
            sim.Steps(2);
            sim.Checkpoints.Take(CheckpointKind.EntryPrep, TestBodies.Earth, -1);
            int position = sim.Checkpoints.Checkpoints.Count - 1;
            const int steps = 25000;
            sim.Steps(steps);
            ulong first = StateHash.Of(sim.Universe);
            EntryMemory memory = mission.Vehicle.Program.Entry;
            int events = sim.Universe.Mission.Events.Count;
            TestContext.WriteLine($"after {steps * sim.Settings.FixedStep:F0} s: {mission.Vehicle.Program.Active} {memory.Phase}, bank {memory.BankCommand / Deg:F1}°, " +
                                  $"{memory.Predictions} predictions, ablator {mission.Shield?.AblatorUsed:F2} kg, {events} mission events");
            Assert.That(sim.Checkpoints.Restore(position), Is.True);
            sim.Steps(steps);
            VehicleState again = sim.Universe.Vehicles[0];
            Assert.That(StateHash.Of(sim.Universe), Is.EqualTo(first), "bit-identical after the restore");
            Assert.That(again.Program.Entry.Predictions, Is.EqualTo(memory.Predictions), "the guidance's memory replayed");
            Assert.That(sim.Universe.Mission.Events.Count, Is.EqualTo(events), "the mission record replayed");
        }
    }
}
