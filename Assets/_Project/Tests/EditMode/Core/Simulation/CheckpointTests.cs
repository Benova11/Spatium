using NUnit.Framework;
using Spatium.Core.Flight;
using Spatium.Core.Math;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Core.Simulation
{
    /// <summary>
    /// The in-memory checkpoints (UX §12.1): a snapshot, an advance, a restore and the same advance again give the identical universe, bit for
    /// bit — across an EXEC burn (program memory, the node burn record, engines, tanks, the plan) — and a checkpoint is reusable; EXEC's
    /// approach to its ignition takes the "before the burn" checkpoint by itself.
    /// </summary>
    public sealed class CheckpointTests
    {
        [Test]
        public void Restoring_a_checkpoint_replays_an_EXEC_burn_bit_for_bit()
        {
            TestSimulation sim = TestSimulation.EarthWithoutAir();
            double mu = TestBodies.EarthMu, r = TestBodies.EarthRadius + 200e3;
            VehicleState vehicle = sim.Spawn(TestParts.SingleStage(), new Vector3d(r, 0, 0), new Vector3d(0, System.Math.Sqrt(mu / r), 0), QuaternionD.Identity,
                Situation.Flying);
            sim.Universe.ActiveVehicleId = vehicle.Id;
            sim.Input(vehicle, 0, AttitudeMode.StabilityAssist, Vector3d.UnitZ, 1);
            sim.Steps(1);
            int node = sim.PlanEditor.Add(vehicle.Id, sim.Universe.Time + 300.0).NodeId;
            sim.PlanEditor.SetComponents(vehicle.Id, node, 50.0, 0, 0);
            sim.Inputs.TryRead(vehicle.Id, out ControlInput pilot);
            sim.Inputs.Write(vehicle.Id, pilot.WithProgram(FlightProgramId.Execute));
            sim.Steps(10);
            Assert.That(sim.Checkpoints.Checkpoints, Has.Some.Matches<Checkpoint>(c => c.Kind == CheckpointKind.BeforeBurn && c.Index == node),
                "EXEC within 10 min of its ignition: checkpointed");

            sim.Checkpoints.Take(CheckpointKind.BeforeBurn, vehicle.ReferenceBody, node);
            int position = sim.Checkpoints.Checkpoints.Count - 1;
            const int steps = 20000; // 400 s: the wait, the burn, the cut-off
            sim.Steps(steps);
            ulong first = StateHash.Of(sim.Universe);
            Assert.That(vehicle.Program.Outcome, Is.EqualTo(ProgramOutcome.Completed), "the burn flown");

            Assert.That(sim.Checkpoints.Restore(position), Is.True);
            VehicleState restored = sim.Universe.Vehicles[0];
            Assert.That(restored.Program.Active, Is.EqualTo(FlightProgramId.Execute), "back before the burn, EXEC engaged");
            sim.Steps(steps);
            ulong second = StateHash.Of(sim.Universe);
            Assert.That(second, Is.EqualTo(first), "the same advance after the restore: bit-identical");
            Assert.That(sim.Universe.Vehicles[0].Program.Report.Value2, Is.EqualTo(vehicle.Program.Report.Value2), "the same residual");

            Assert.That(sim.Checkpoints.Restore(position), Is.True, "a checkpoint is reusable");
            sim.Steps(steps);
            Assert.That(StateHash.Of(sim.Universe), Is.EqualTo(first));
        }
    }
}
