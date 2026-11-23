using NUnit.Framework;
using Spatium.Core.Aerodynamics;
using Spatium.Core.Flight;
using Spatium.Core.Math;
using Spatium.Core.Simulation;
using Spatium.Core.Structure;
using Spatium.Core.Vehicles;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Sim
{
    /// <summary>
    /// Structural loads in flight (category LongRun, ADR-0018), on LV-1 (<see cref="TestVehicles.Lv1"/>), its parts sized
    /// to their design compressions (<see cref="StructuralLimitRules.ForDesignCompression"/>: 1.5 × the larger of the
    /// nominal peak and a design qα of 3,500 Pa·rad, the booster tanks also for full gimbal at max-Q): the nominal ascent
    /// stays under 70 % of failure at every connection; a hard pitch-over near max-Q, or a sustained angle of attack of
    /// about 11° at max-Q (qα ≈ 6,000 Pa·rad), breaks it on bending at its most utilised joint — the fairing's, an
    /// unpressurised shell — and the pieces fly on stably until they are down.
    /// </summary>
    [Category("LongRun")]
    public sealed class StructureMissionTests
    {
        /// <summary>The pitch-over starts on the way up to max-Q (LV-1 peaks at ≈ 35 kPa), Pa.</summary>
        const double ForcingPressure = 25000;

        /// <summary>Time the pieces are given to come down after the pitch-over, s.</summary>
        const double Horizon = 900;

        /// <summary>Tumbling debris stays well under this, rad/s (aerodynamic damping bounds it; a runaway would not).</summary>
        const double MaxDebrisRate = 10;

        [SetUp]
        public void OnlyWhenRequested() => LongRunGate.RequireRequest();

        [Test]
        public void LV1_nominal_ascent_peaks_below_70_percent_of_failure_at_every_connection()
        {
            var mission = new AscentMission(TestVehicles.Lv1(), AscentMission.Lv1Parameters);
            Assert.That(mission.Fly(1500), Is.True, "orbit reached");
            MissionRunTests.Report(mission);
            TestContext.WriteLine(mission.Structure.Table());
            Assert.That(mission.Sim.Events.Broken, Is.Empty, "nothing broke");
            Assert.That(mission.Structure.MaxUtilisation, Is.LessThan(0.7), "every connection under 70 % of its failure load");
            Assert.That(mission.Vehicle.MaxStructuralLoad.Utilisation, Is.EqualTo(mission.Structure.MaxUtilisation).Within(1e-12), "the saved peak");
        }

        /// <summary>
        /// Off-nominal: from q = 25 kPa on the way up to max-Q the program keeps the throttle and staging but the nose is
        /// commanded <paramref name="degrees"/> above the air-relative prograde - a hard pitch-over. LV-1 breaks within
        /// seconds, near max-Q, on bending at the joint whose compression-plus-bending utilisation is highest; then every
        /// piece flies on with a finite state and bounded angular rate until it is on the ground.
        /// </summary>
        [TestCase(60.0)]
        [TestCase(90.0)]
        public void LV1_pitched_hard_over_near_max_Q_breaks_on_bending_at_its_most_utilised_joint_and_the_debris_stays_stable(double degrees)
        {
            Offnominal run = Fly(degrees, PitchedUp, Horizon);
            run.AssertBrokeOnBendingNearMaxQ();
            run.AssertDebrisStableUntilDown();
        }

        /// <summary>
        /// A sustained angle of attack at max-Q: from q = 25 kPa the nose is held <paramref name="degrees"/> to the side of
        /// the air-relative prograde (sideways, so the hold stays defined as the path turns), throttle and staging by the
        /// program. Since S5 T2 the controller counters the air's moment (its disturbance estimate), so the angle of attack flies at the
        /// command — asserted (S5 T9, review C9): the held case within 0.5° of it, the breaking case never above it and at least 90 % of
        /// it by the break. A held 6° (≈ 5.8° flown) loads the fairing's joint to about 88 % and holds; 12° commanded reaches ≈ 11.2°
        /// before the fairing's joint breaks near max-Q (q ≈ 34 kPa: qα ≈ 6,600 Pa·rad). (Before S5 T2 the loop let the air carry the
        /// angle a degree or two past the command, so 10° broke; flown at the command it holds, hence the 12° case.) The interstage, sized
        /// by its 4 g compression at the end of the first-stage burn, would need qα ≈ 13,000.
        /// </summary>
        [TestCase(6.0, false)]
        [TestCase(12.0, true)]
        public void LV1_held_at_a_sustained_angle_of_attack_near_max_Q(double degrees, bool breaks)
        {
            Offnominal run = Fly(degrees, Sideways, breaks ? Horizon : SustainedHold);
            double commanded = degrees * MathD.DegreesToRadians;
            if (!breaks)
            {
                Assert.That(run.Sim.Events.Broken, Is.Empty, "held");
                Assert.That(run.Peak, Is.LessThan(1.0));
                Assert.That(run.Flown, Is.EqualTo(commanded).Within(0.5 * MathD.DegreesToRadians), "the angle of attack flown at the command");
                return;
            }

            Assert.That(run.Flown, Is.InRange(0.9 * commanded, commanded), "the angle of attack flown up to the command, not past it, before the break");
            run.AssertBrokeOnBendingNearMaxQ();
            run.AssertDebrisStableUntilDown();
        }

        /// <summary>How long a hold that is expected to survive is flown, s.</summary>
        const double SustainedHold = 40;

        /// <summary>The air-relative prograde turned up (toward the local vertical) by <paramref name="angle"/>.</summary>
        static Vector3d PitchedUp(TestSimulation sim, VehicleState vehicle, double angle)
        {
            Vector3d prograde = Air(sim, vehicle).AirVelocity.Normalized;
            Vector3d up = vehicle.Position.Normalized;
            Vector3d normal = (up - prograde * Vector3d.Dot(up, prograde)).Normalized;
            return prograde * System.Math.Cos(angle) + normal * System.Math.Sin(angle);
        }

        /// <summary>The air-relative prograde turned sideways (out of the vertical plane) by <paramref name="angle"/>.</summary>
        static Vector3d Sideways(TestSimulation sim, VehicleState vehicle, double angle)
        {
            Vector3d prograde = Air(sim, vehicle).AirVelocity.Normalized;
            Vector3d side = Vector3d.Cross(prograde, vehicle.Position.Normalized).Normalized;
            return prograde * System.Math.Cos(angle) + side * System.Math.Sin(angle);
        }

        /// <summary>
        /// Flies LV-1 to q = 25 kPa, then holds <paramref name="hold"/>(<paramref name="degrees"/>) with the program's
        /// throttle and staging until the first break (then the throttle closes), and on until every piece is down or
        /// <paramref name="seconds"/> pass.
        /// </summary>
        static Offnominal Fly(double degrees, System.Func<TestSimulation, VehicleState, double, Vector3d> hold, double seconds)
        {
            double angle = degrees * MathD.DegreesToRadians;
            var mission = new AscentMission(TestVehicles.Lv1(), AscentMission.Lv1Parameters);
            TestSimulation sim = mission.Sim;
            VehicleState vehicle = mission.Vehicle;
            mission.Engage();
            sim.StepUntil(() => vehicle.Situation == Situation.Flying && Air(sim, vehicle).DynamicPressure >= ForcingPressure, 5000);
            // The forced attitude from here is the test's: the pilot takes over (since T4 the engaged program is vehicle state and
            // would otherwise keep writing its own command over the test's input).
            sim.Inputs.TryRead(vehicle.Id, out ControlInput engaged);
            sim.Inputs.Write(vehicle.Id, engaged.DisengagedByPilot());
            sim.Steps(1);
            var run = new Offnominal { Sim = sim, ForcedAt = sim.Universe.Time };

            double end = run.ForcedAt + seconds;
            var lastLoads = new System.Collections.Generic.List<ConnectionLoad>();
            while (sim.Universe.Time < end && !AllDown(sim))
            {
                if (sim.Events.Broken.Count == 0)
                {
                    var scratch = new FlightProgramState();
                    scratch.Engage(FlightProgramId.Ascent, mission.Program);
                    ControlInput program = sim.Guidance.Guide(sim.Reader(vehicle), new ControlInput(0, 0, 0, 0, AttitudeMode.HoldDirection, Vector3d.UnitZ, vehicle.Commands.LastStageRequestCount), scratch,
                        new Spatium.Core.Simulation.StepContext(sim.Universe.Time, sim.Settings.FixedStep, sim.Universe.StepCount));
                    sim.Inputs.Write(vehicle.Id, new ControlInput(program.Throttle, 0, 0, 0, AttitudeMode.HoldDirection, hold(sim, vehicle, angle), program.StageRequestCount));
                }

                sim.Steps(1);
                if (sim.Events.Broken.Count == 0)
                {
                    run.Peak = System.Math.Max(run.Peak, vehicle.Structure.Worst.Utilisation);
                    run.Flown = System.Math.Max(run.Flown, Air(sim, vehicle).AngleOfAttack);
                    lastLoads.Clear();
                    lastLoads.AddRange(sim.StructureReader.Connections(vehicle.Id));
                }
                else if (run.ExpectedChild < 0)
                {
                    // The structure reader shows the pieces from the breaking step on: the whole vehicle's last loads are
                    // those of the step before, one fixed step from the failure.
                    run.ExpectedChild = HighestBucklingUtilisation(sim, lastLoads);
                    run.PressureAtBreak = Air(sim, vehicle).DynamicPressure;
                    sim.Inputs.Write(vehicle.Id, new ControlInput(0, 0, 0, 0, AttitudeMode.StabilityAssist, Vector3d.Zero, vehicle.Commands.LastStageRequestCount));
                }

                foreach (VehicleState piece in sim.Universe.Vehicles)
                {
                    Assert.That(Finite(piece.Position) && Finite(piece.Velocity) && Finite(piece.AngularVelocity), Is.True, $"{piece.Name} state finite");
                    run.MaxRate = System.Math.Max(run.MaxRate, piece.AngularVelocity.Magnitude);
                }
            }

            foreach (PartBroken broken in sim.Events.Broken)
            {
                TestContext.WriteLine($"T+{broken.Time - run.ForcedAt:F2} s: {broken.Vehicle} broke at part #{broken.PartInstanceId} on {broken.Component}, {broken.Load / 1000:F0} k of {broken.Limit / 1000:F0} k");
            }

            foreach (VehicleState piece in sim.Universe.Vehicles)
            {
                TestContext.WriteLine($"{piece.Name} ({piece.Parts.Count} parts, {piece.Stages.Count} stages): {piece.Situation}");
            }

            TestContext.WriteLine($"commanded {degrees} deg, flown up to {run.Flown * MathD.RadiansToDegrees:F1} deg before any break; peak utilisation {run.Peak * 100:F0} %; " +
                                  $"q at the first break {run.PressureAtBreak / 1000:F1} kPa; largest angular rate {run.MaxRate:F2} rad/s; ended T+{sim.Universe.Time - run.ForcedAt:F0} s");
            return run;
        }

        /// <summary>One off-nominal flight's outcome.</summary>
        sealed class Offnominal
        {
            public TestSimulation Sim;
            public double ForcedAt, Peak, Flown, PressureAtBreak, MaxRate;
            public int ExpectedChild = -1;

            public void AssertBrokeOnBendingNearMaxQ()
            {
                Assert.That(Sim.Events.Broken, Is.Not.Empty, "it broke");
                Assert.That(Sim.Events.Broken[0].Component, Is.EqualTo(LoadComponent.Bending), "on bending");
                Assert.That(Sim.Events.Broken[0].PartInstanceId, Is.EqualTo(ExpectedChild), "at the joint with the highest compression-plus-bending utilisation");
                Assert.That(PressureAtBreak, Is.GreaterThan(20000), "near max-Q");
            }

            public void AssertDebrisStableUntilDown()
            {
                Assert.That(MaxRate, Is.LessThan(MaxDebrisRate), "angular rates bounded");
                Assert.That(AllDown(Sim), Is.True, "every piece on the ground within the horizon");
            }
        }

        static FlightConditions Air(TestSimulation sim, VehicleState vehicle) =>
            sim.Conditions.For(vehicle.ReferenceBody, vehicle.Position, vehicle.Velocity, vehicle.Attitude);

        static bool AllDown(TestSimulation sim)
        {
            foreach (VehicleState piece in sim.Universe.Vehicles)
            {
                if (piece.Situation != Situation.Destroyed && piece.Situation != Situation.Landed && piece.Situation != Situation.Splashed)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// The child part of the connection with the highest compression-plus-bending utilisation, recomputed from the loads
        /// and each side's limits ((N − P)/N_c + M/M_b, the shell's buckling interaction with the part's pressure preload P);
        /// prints every connection.
        /// </summary>
        static int HighestBucklingUtilisation(TestSimulation sim, System.Collections.Generic.IReadOnlyList<ConnectionLoad> loads)
        {
            int child = -1;
            double best = 0;
            for (int i = 0; i < loads.Count; i++)
            {
                ConnectionLoad load = loads[i];
                StructuralLimits a = Limits(sim, load.ChildPartInstanceId), b = Limits(sim, load.ParentPartInstanceId);
                double utilisation = System.Math.Max(Buckling(load, a), Buckling(load, b));
                TestContext.WriteLine($"  {load.ParentName} -> {load.ChildName} #{load.ChildPartInstanceId}: bending {load.Bending / 1000:F0} kN m, " +
                                      $"axial {load.Axial / 1000:F0} kN, shear {load.Shear / 1000:F0} kN; compression + bending {utilisation * 100:F0} %; governing {load.Governing} {load.Utilisation * 100:F0} %");
                if (utilisation > best)
                {
                    best = utilisation;
                    child = load.ChildPartInstanceId;
                }
            }

            return child;
        }

        static double Buckling(ConnectionLoad load, StructuralLimits side) =>
            (load.Axial - side.PressurePreload) / side.MaxCompression + load.Bending / side.MaxBending;

        static StructuralLimits Limits(TestSimulation sim, int instanceId)
        {
            foreach (VehicleState piece in sim.Universe.Vehicles)
            {
                int index = piece.IndexOfPart(instanceId);
                if (index >= 0)
                {
                    return sim.Parts.Get(piece.Parts[index].DefinitionId).Structure;
                }
            }

            throw new System.InvalidOperationException($"No part #{instanceId}.");
        }

        static bool Finite(Vector3d v) => !double.IsNaN(v.X + v.Y + v.Z) && !double.IsInfinity(v.X + v.Y + v.Z);
    }
}
