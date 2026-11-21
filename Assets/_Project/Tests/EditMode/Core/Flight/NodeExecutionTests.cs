using NUnit.Framework;
using Spatium.Core.Flight;
using Spatium.Core.Math;
using Spatium.Core.Orbits;
using Spatium.Core.Planning;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Core.Flight
{
    /// <summary>
    /// EXEC on a vacuum test burn (flight-dynamics brief §B acceptance, §G row "Node execution in LEO (100 m/s)"): a 100 m/s
    /// prograde node from a 200 km circular Earth orbit, flown by the program on a pod-tank-engine stage — ignition at
    /// t_n − t½ to one step, the residual within 0.02 m/s (the cut-off inside the step), the apoapsis within 2 km of the
    /// impulsive plan's; the node is DONE and leaves the plan. With and without the engine's 2 s spool (tail-off anticipated).
    /// </summary>
    public sealed class NodeExecutionTests
    {
        const double Altitude = 200e3, NodeDelay = 600.0, DeltaV = 100.0;

        static VehicleState InOrbit(TestSimulation sim, VehicleBlueprint blueprint)
        {
            double mu = TestBodies.EarthMu, r = TestBodies.EarthRadius + Altitude;
            var position = new Vector3d(r, 0, 0);
            var velocity = new Vector3d(0, System.Math.Sqrt(mu / r), 0);
            // Nose along −Z of the orbit plane (a quarter turn from the burn): ORIENT has to work.
            VehicleState vehicle = sim.Spawn(blueprint, position, velocity, QuaternionD.Identity, Situation.Flying);
            sim.Universe.ActiveVehicleId = vehicle.Id;
            // Light the stage with the throttle closed (as after an ascent: the engine waits, no restart used).
            sim.Input(vehicle, 0, AttitudeMode.StabilityAssist, Vector3d.UnitZ, 1);
            sim.Steps(1);
            return vehicle;
        }

        static (double apoapsis, double periapsis) Apsides(StateVector state, double mu)
        {
            double r = state.Position.Magnitude;
            double a = 1.0 / (2.0 / r - state.Velocity.SqrMagnitude / mu);
            double h = Vector3d.Cross(state.Position, state.Velocity).Magnitude;
            double e = System.Math.Sqrt(System.Math.Max(0, 1 - h * h / (mu * a)));
            return (a * (1 + e), a * (1 - e));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void EXEC_flies_a_100_m_s_prograde_node_onto_the_impulsive_apoapsis_with_the_residual_inside_the_step(bool spooling)
        {
            TestSimulation sim = TestSimulation.EarthWithoutAir();
            VehicleState vehicle = InOrbit(sim, spooling ? TestParts.SpoolingStage() : TestParts.SingleStage());
            double nodeTime = sim.Universe.Time + NodeDelay;
            PlanEditResult added = sim.PlanEditor.Add(vehicle.Id, nodeTime);
            sim.PlanEditor.SetComponents(vehicle.Id, added.NodeId, DeltaV, 0, 0);
            Assert.That(sim.Anchoring.TryAnchor(vehicle.Id, vehicle.FlightPlan, nodeTime, Spatium.Core.Prediction.PredictionPrecision.Fine,
                out ManoeuvreAnchor anchor), Is.True);
            StateVector impulsive = new StateVector(anchor.State.Position, anchor.State.Velocity + vehicle.FlightPlan.Nodes[0].DeltaVIn(anchor.Basis));
            (double plannedApoapsis, _) = Apsides(impulsive, TestBodies.EarthMu);

            Assert.That(sim.Computer.Availability(vehicle.Id, FlightProgramId.Execute).IsAvailable, Is.True, "EXEC is available");
            sim.Inputs.TryRead(vehicle.Id, out ControlInput pilot);
            sim.Inputs.Write(vehicle.Id, pilot.WithProgram(FlightProgramId.Execute));

            double ignition = double.NaN, lead = double.NaN;
            bool burning = false;
            int steps = sim.StepUntil(() =>
            {
                FlightProgramState input = vehicle.Program;
                if (input.Active == FlightProgramId.Execute && double.IsNaN(lead) && input.Execution.Phase != ProgramPhase.None)
                {
                    lead = nodeTime - input.Execution.IgnitionTime;
                }

                if (double.IsNaN(ignition) && input.Active == FlightProgramId.Execute && BurnRemaining.IsIgnited(input.Execution))
                {
                    ignition = input.Execution.ThrottleOpenedAt;
                }

                burning |= sim.ExecStatus.PhaseOf(vehicle.Id, added.NodeId) == NodeExecutionPhase.Burning;
                return input.Outcome != ProgramOutcome.None;
            }, (int)((NodeDelay + 120) / sim.Settings.FixedStep));

            FlightProgramState last = vehicle.Program;
            (double flownApoapsis, _) = Apsides(vehicle.State, TestBodies.EarthMu);
            ProgramReport report = last.Report;
            TestContext.WriteLine($"spool {spooling}: lead {lead:F3} s, ignition at t_n − {nodeTime - ignition:F3} s, done after {steps * 0.02:F1} s; " +
                                  $"{last.Outcome}, residual {report.Value1 * 1000:F2} mm/s along, {report.Value2 * 1000:F2} mm/s total (P {report.Residual.X:F4}, " +
                                  $"N {report.Residual.Y:F4}, R {report.Residual.Z:F4}); apoapsis {(flownApoapsis - plannedApoapsis) / 1000:F3} km off the impulsive plan");

            Assert.That(last.Outcome, Is.EqualTo(ProgramOutcome.Completed));
            Assert.That(burning, Is.True, "the node read BURNING during the burn");
            Assert.That(nodeTime - ignition, Is.EqualTo(lead).Within(sim.Settings.FixedStep), "t_start = t_n − t½ to one step");
            Assert.That(report.Value2, Is.LessThanOrEqualTo(0.02), "residual ≤ 0.02 m/s with the cut-off inside the step");
            Assert.That(flownApoapsis - plannedApoapsis, Is.EqualTo(0).Within(2000), "apoapsis within 2 km of the impulsive plan");
            Assert.That(vehicle.FlightPlan.Count, Is.EqualTo(0), "the DONE node left the plan");
            Assert.That(sim.ExecStatus.PhaseOf(vehicle.Id, added.NodeId), Is.EqualTo(NodeExecutionPhase.Done));
        }

        /// <summary>
        /// S4 T11 item 4 (confirmed defect): taking over EXEC mid-burn keeps the burn's baseline — the vehicle's saved burn record, seeded by
        /// EXEC's ignition — so the hand-flown remaining Δv continues from EXEC's Δv_go (not the whole node again), keeps falling as the
        /// pilot burns on, and the node reads BURNING.
        /// </summary>
        [Test]
        public void Taking_over_EXEC_mid_burn_continues_the_remaining_delta_v()
        {
            TestSimulation sim = TestSimulation.EarthWithoutAir();
            VehicleState vehicle = InOrbit(sim, TestParts.SingleStage());
            double nodeTime = sim.Universe.Time + NodeDelay;
            PlanEditResult added = sim.PlanEditor.Add(vehicle.Id, nodeTime);
            sim.PlanEditor.SetComponents(vehicle.Id, added.NodeId, DeltaV, 0, 0);
            sim.Inputs.TryRead(vehicle.Id, out ControlInput pilot);
            sim.Inputs.Write(vehicle.Id, pilot.WithProgram(FlightProgramId.Execute));
            sim.StepUntil(() => BurnRemaining.IsIgnited(vehicle.Program.Execution) && sim.Telemetry.TryGet(vehicle.Id, out var t) && t.Thrust > 0,
                (int)((NodeDelay + 60) / sim.Settings.FixedStep));
            sim.Steps(100);

            NodeExecutionMemory exec = vehicle.Program.Execution;
            double execToGo = BurnRemaining.ToGo(in exec, vehicle.SensedDeltaV).Magnitude;
            Assert.That(vehicle.BurnRecord.Covers(added.NodeId), Is.True, "EXEC's ignition seeded the record");
            Assert.That(vehicle.BurnRecord.SensedAtStart.X, Is.EqualTo(exec.SensedAtIgnition.X), "the same baseline");

            sim.Inputs.TryRead(vehicle.Id, out ControlInput held);
            sim.Inputs.Write(vehicle.Id, held.DisengagedByPilot());
            sim.Steps(1);
            Assert.That(vehicle.Program.Outcome, Is.EqualTo(ProgramOutcome.InterruptedByPilot));
            double handToGo = BurnRemaining.SinceStart(added.NodeId, exec.DeltaV, vehicle.SensedDeltaV, vehicle.BurnRecord).Magnitude;
            TestContext.WriteLine($"EXEC to go {execToGo:F3} m/s; by hand one step later {handToGo:F3} m/s (node {DeltaV} m/s)");
            Assert.That(handToGo, Is.LessThan(execToGo).And.GreaterThan(execToGo - 1.0), "continues (one step of thrust less), not the whole node");

            sim.Steps(50);
            double later = BurnRemaining.SinceStart(added.NodeId, exec.DeltaV, vehicle.SensedDeltaV, vehicle.BurnRecord).Magnitude;
            Assert.That(later, Is.LessThan(handToGo), "falls as the pilot burns on");
            Assert.That(sim.ExecStatus.PhaseOf(vehicle.Id, added.NodeId), Is.EqualTo(NodeExecutionPhase.Burning), "BURNING by hand");
        }

        /// <summary>
        /// S4 T11 item 6: a reference-body change under thrust (the frame handoff's re-expression, done here directly — Earth → Moon,
        /// positions and velocities shifted by the Moon's state) cuts the engine that step and releases
        /// <see cref="ProgramOutcome.FrameChanged"/> with Δv_go along the burn (sensed Δv is frame-free: 100 m/s less what was flown);
        /// the node stays in the plan. Before, the old body's μ and planned energy met the new frame's state.
        /// </summary>
        [Test]
        public void EXEC_cuts_and_lets_go_when_the_frame_changes_mid_burn()
        {
            TestSimulation sim = TestSimulation.EarthWithoutAir();
            VehicleState vehicle = InOrbit(sim, TestParts.SingleStage());
            double nodeTime = sim.Universe.Time + NodeDelay;
            PlanEditResult added = sim.PlanEditor.Add(vehicle.Id, nodeTime);
            sim.PlanEditor.SetComponents(vehicle.Id, added.NodeId, DeltaV, 0, 0);
            sim.Inputs.TryRead(vehicle.Id, out ControlInput pilot);
            sim.Inputs.Write(vehicle.Id, pilot.WithProgram(FlightProgramId.Execute));
            sim.StepUntil(() => BurnRemaining.IsIgnited(vehicle.Program.Execution) && sim.Telemetry.TryGet(vehicle.Id, out var t) && t.Thrust > 0,
                (int)((NodeDelay + 60) / sim.Settings.FixedStep));
            sim.Steps(100);
            Vector3d flown = vehicle.SensedDeltaV - vehicle.Program.Execution.SensedAtIgnition;
            Vector3d unit = vehicle.Program.Execution.DeltaV.Normalized;

            StateVector moon = sim.Ephemeris.StateRelativeTo(TestBodies.Moon, TestBodies.Earth, sim.Universe.Time);
            vehicle.ReferenceBody = TestBodies.Moon;
            vehicle.Position -= moon.Position;
            vehicle.Velocity -= moon.Velocity;
            sim.Steps(2);

            FlightProgramState program = vehicle.Program;
            sim.Telemetry.TryGet(vehicle.Id, out VehicleTelemetrySnapshot after);
            Assert.That(program.Outcome, Is.EqualTo(ProgramOutcome.FrameChanged));
            Assert.That(program.Report.Value1, Is.EqualTo(DeltaV - Vector3d.Dot(flown, unit)).Within(1e-6), "Δv_go along the burn at the change");
            Assert.That(after.Thrust, Is.EqualTo(0.0), "engine cut");
            Assert.That(vehicle.FlightPlan.IndexOf(added.NodeId), Is.GreaterThanOrEqualTo(0), "the node is kept");
        }

        /// <summary>
        /// The cut-off inside the step as a general propulsion capability: a constant-thrust engine (no spool) commanded off
        /// 0.37 of the way into a step gives exactly the rocket equation's Δv for the burn time up to that instant.
        /// </summary>
        [Test]
        public void An_engine_cut_inside_a_step_gives_the_impulse_up_to_the_cut_off_instant()
        {
            TestSimulation sim = TestSimulation.FreeSpace();
            VehicleState vehicle = sim.SpawnFlying(TestParts.SingleStage());
            sim.Input(vehicle, 0, AttitudeMode.Free, Vector3d.Zero, 1);
            sim.Steps(1);
            double m0 = sim.Mass.Get(vehicle).Mass;
            Vector3d sensed0 = vehicle.SensedDeltaV;
            double start = sim.Universe.Time;
            const int whole = 100;
            const double fraction = 0.37;
            double cut = start + (whole + fraction) * sim.Settings.FixedStep;
            sim.Inputs.Write(vehicle.Id, new ControlInput(1, 0, 0, 0, AttitudeMode.Free, Vector3d.Zero, 1).WithShutdownAt(cut));
            sim.Steps(whole + 3);

            double ve = TestParts.EngineS2IspVac * PhysicalConstants.StandardGravity;
            double flow = TestParts.EngineS2Thrust / ve;
            double expected = ve * System.Math.Log(m0 / (m0 - flow * (cut - start)));
            double flown = (vehicle.SensedDeltaV - sensed0).Magnitude;
            TestContext.WriteLine($"Δv {flown:F6} m/s, rocket equation {expected:F6} m/s; one step is {flow * ve / m0 * sim.Settings.FixedStep:F4} m/s");
            Assert.That(flown, Is.EqualTo(expected).Within(1e-6 * expected));
        }
    }
}
