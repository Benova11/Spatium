using NUnit.Framework;
using Spatium.Core.Flight;
using Spatium.Core.Math;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;
using Spatium.Tests.EditMode.Core.Support;
using Spatium.Tests.EditMode.Sim;

namespace Spatium.Tests.EditMode.Core.Flight
{
    /// <summary>
    /// The ascent program's two guards that hold for any vehicle (flight-dynamics brief §A): it never fires a stage beyond
    /// the payload marker, and when the ascent stages are spent short of orbit it lets go and says why; and the sensed Δv
    /// powered guidance steers on is what the vehicle's velocity gained, in free space.
    /// </summary>
    public sealed class AscentProgramTests
    {
        /// <summary>
        /// The two-stage launcher with its marker on the first stage (activation 0: ignition and clamp release): the first
        /// stage burns out far short of orbit, the program never fires the upper stage's activation, and it lets go with
        /// <see cref="ProgramOutcome.AscentStagesSpent"/>.
        /// </summary>
        [Test]
        public void The_program_never_fires_a_stage_past_the_payload_marker_and_lets_go_when_the_ascent_stages_are_spent()
        {
            VehicleBlueprint launcher = TestVehicles.TwoStageLauncher();
            var marked = new VehicleBlueprint(launcher.Name, launcher.Parts, launcher.Stages, ascentStageLimit: 0);
            var mission = new AscentMission(marked, AscentMission.Parameters);
            mission.Engage();
            TestSimulation sim = mission.Sim;
            int steps = sim.StepUntil(() => mission.Vehicle.Program.Outcome != ProgramOutcome.None, 30000);

            FlightProgramState last = mission.Vehicle.Program;
            TestContext.WriteLine($"let go after {steps * sim.Settings.FixedStep:F1} s: {last.Outcome}, stage {mission.Vehicle.CurrentStage}");
            Assert.That(last.Engaged, Is.False, "the program let go");
            Assert.That(last.Outcome, Is.EqualTo(ProgramOutcome.InsufficientDeltaV).Or.EqualTo(ProgramOutcome.AscentStagesSpent),
                "and says why (since T4 the converged guidance sees the marked stages short of v_go first: InsufficientDeltaV)");
            Assert.That(mission.Vehicle.CurrentStage, Is.EqualTo(1), "only the marked activation fired");
            Assert.That(mission.Vehicle.IndexOfPart(TestVehicles.S2Engine), Is.GreaterThanOrEqualTo(0), "the upper stage is still attached");
            foreach (EngineStateChanged change in sim.Events.Engines)
            {
                Assert.That(change.PartInstanceId == TestVehicles.S2Engine && change.Change == EngineEvent.Ignited, Is.False,
                    "the upper engine never lit");
            }
        }

        /// <summary>In free space a straight burn's sensed Δv is the velocity it gave the vehicle, vector for vector.</summary>
        [Test]
        public void In_free_space_the_sensed_delta_v_is_the_velocity_gained()
        {
            TestSimulation sim = TestSimulation.FreeSpace();
            VehicleState vehicle = sim.SpawnFlying(TestParts.SingleStage());
            Vector3d start = vehicle.Velocity, sensed = vehicle.SensedDeltaV;
            sim.Input(vehicle, 1.0, AttitudeMode.HoldDirection, vehicle.Attitude.Rotate(Vector3d.UnitZ), 1);
            sim.Steps(1500);

            Vector3d gained = vehicle.Velocity - start, measured = vehicle.SensedDeltaV - sensed;
            TestContext.WriteLine($"gained {gained.Magnitude:F4} m/s, sensed {measured.Magnitude:F4} m/s");
            Assert.That(gained.Magnitude, Is.GreaterThan(100), "the burn ran");
            Assert.That(Vector3d.Distance(gained, measured), Is.LessThan(1e-9 * gained.Magnitude), "sensed = gained");
        }
    }
}
