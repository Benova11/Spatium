using NUnit.Framework;
using Spatium.Core.Flight;
using Spatium.Core.Math;
using Spatium.Core.Orbits;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Core.Vehicles
{
    /// <summary>One stage counter: consumed requests carry over to separated pieces, and only successful activations count.</summary>
    public sealed class StageCounterTests
    {
        [Test]
        public void A_separated_lower_stage_under_guidance_does_not_fire_stages()
        {
            // LV-1 in flight: light the boosters, release, then separate while they still burn. The spent stage keeps the
            // consumed count (3) and its remaining stage list; guidance on it (engines lit or relightable: no stage wanted)
            // asks for nothing — a fresh counter of 0 would have replayed requests 1..3 against its stage list.
            TestSimulation sim = TestSimulation.Earth();
            double r = TestBodies.EarthRadius + 150000;
            VehicleState main = sim.Factory.Create(TestVehicles.Lv1(), new VehiclePlacement(TestBodies.Earth,
                new StateVector(new Vector3d(r, 0, 0), new Vector3d(0, 3000, 0)), QuaternionD.LookRotation(Vector3d.UnitY, Vector3d.UnitX), Vector3d.Zero, Situation.Flying));
            for (int press = 1; press <= 3; press++)
            {
                sim.ProgramInput(main, 1, AttitudeMode.StabilityAssist, Vector3d.Zero, press);
                sim.Steps(1);
            }

            Assert.That(sim.Universe.Vehicles.Count, Is.EqualTo(2));
            VehicleState spent = sim.Universe.Vehicles[1];
            Assert.That(main.Commands.LastStageRequestCount, Is.EqualTo(3));
            Assert.That(spent.Commands.LastStageRequestCount, Is.EqualTo(3), "the count carries over");
            Assert.That(spent.CurrentStage, Is.EqualTo(3));
            Assert.That(sim.Modules.AnyEngineIgnited(spent.Parts) || sim.Modules.AnyEngineRestartable(spent.Parts), Is.True,
                "its boosters burn or can relight (shut down by the separated piece's fresh throttle 0)");

            // The ascent program engaged on the spent stage, flown by the guidance phase every step.
            sim.Inputs.Write(spent.Id, new ControlInput(0, 0, 0, 0, AttitudeMode.StabilityAssist, Vector3d.Zero, 3).WithAscent(Sim.AscentMission.Parameters));
            for (int i = 0; i < 50; i++)
            {
                sim.ProgramInput(main, 0, AttitudeMode.StabilityAssist, Vector3d.Zero, 3);
                sim.Steps(1);
            }

            Assert.That(spent.CurrentStage, Is.EqualTo(3), "no stage fired on the spent stage");
            Assert.That(spent.Commands.LastStageRequestCount, Is.EqualTo(3));
            Assert.That(sim.Events.Separations.Count, Is.EqualTo(1));
        }

        [Test]
        public void A_pilot_press_with_nothing_to_fire_is_consumed_and_never_fires_later()
        {
            TestSimulation sim = TestSimulation.FreeSpace();
            VehicleState vehicle = sim.SpawnFlying(TestParts.SingleStage());
            sim.Input(vehicle, 0, AttitudeMode.Free, Vector3d.Zero, 1);
            sim.Steps(1);
            Assert.That(vehicle.CurrentStage, Is.EqualTo(1));
            Assert.That(vehicle.Commands.LastStageRequestCount, Is.EqualTo(1));

            // A second press with every stage used: consumed (a pilot's press is never held for later), and it holds nothing off rails.
            sim.Input(vehicle, 0, AttitudeMode.Free, Vector3d.Zero, 2);
            sim.Steps(3);
            Assert.That(vehicle.Commands.LastStageRequestCount, Is.EqualTo(2), "consumed");
            Assert.That(sim.Handoff.Assess(vehicle), Is.Not.EqualTo(WarpLimitReason.PilotInput));

            // A stage appears (re-staged): the old press does not fire it.
            vehicle.Stages.Add(new[] { TestParts.Pod });
            sim.Steps(100);
            Assert.That(vehicle.CurrentStage, Is.EqualTo(1), "a press is never replayed");
        }

        [Test]
        public void A_program_request_with_nothing_to_fire_stays_pending_and_fires_when_a_stage_exists()
        {
            TestSimulation sim = TestSimulation.FreeSpace();
            VehicleState vehicle = sim.SpawnFlying(TestParts.SingleStage());
            sim.ProgramInput(vehicle, 0, AttitudeMode.Free, Vector3d.Zero, 1);
            sim.Steps(1);
            sim.ProgramInput(vehicle, 0, AttitudeMode.Free, Vector3d.Zero, 2);
            sim.Steps(3);
            Assert.That(vehicle.Commands.LastStageRequestCount, Is.EqualTo(1), "a failed activation is not counted");
            Assert.That(sim.Handoff.Assess(vehicle), Is.Not.EqualTo(WarpLimitReason.PilotInput));

            vehicle.Stages.Add(new[] { TestParts.Pod });
            sim.Steps(1);
            Assert.That(vehicle.CurrentStage, Is.EqualTo(2), "the program's request was not lost");
            Assert.That(vehicle.Commands.LastStageRequestCount, Is.EqualTo(2));
        }

        /// <summary>
        /// A program engage on its way holds the vehicle off rails until a fixed step has acted on it (the engine-side capture
        /// found an engage sent together with ×1000 warp waiting forever: rails coasts run no flight computer).
        /// </summary>
        [Test]
        public void A_pending_program_request_keeps_the_vehicle_off_rails_until_it_is_consumed()
        {
            TestSimulation sim = TestSimulation.FreeSpace();
            VehicleState vehicle = sim.SpawnFlying(TestParts.SingleStage());
            sim.Input(vehicle, 0, AttitudeMode.Free, Vector3d.Zero, 0);
            sim.Steps(1);
            Assert.That(sim.Handoff.Assess(vehicle), Is.Not.EqualTo(WarpLimitReason.PilotInput));

            sim.Inputs.TryRead(vehicle.Id, out ControlInput input);
            sim.Inputs.Write(vehicle.Id, input.WithProgram(FlightProgramId.Execute));
            Assert.That(sim.Handoff.Assess(vehicle), Is.EqualTo(WarpLimitReason.PilotInput), "the engage is pending");

            sim.Steps(1);
            Assert.That(vehicle.Program.RequestsConsumed, Is.EqualTo(1), "acted on (here refused: no manoeuvre)");
            Assert.That(sim.Handoff.Assess(vehicle), Is.Not.EqualTo(WarpLimitReason.PilotInput));
        }
    }
}
