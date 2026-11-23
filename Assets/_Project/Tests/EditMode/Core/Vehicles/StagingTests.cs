using NUnit.Framework;
using Spatium.Core.Flight;
using Spatium.Core.Math;
using Spatium.Core.Propulsion;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Core.Vehicles
{
    public sealed class StagingTests
    {
        const double EarthMu = 3.986004418e14;
        const double EarthRadius = 6.371e6;

        static T Module<T>(VehicleState vehicle, int instanceId) where T : class, IPartModuleState =>
            (T)vehicle.Parts[vehicle.IndexOfPart(instanceId)].Modules[0];

        [Test]
        public void Two_stage_sequence_releases_the_clamp_burns_stage_one_then_decouples_and_ignites_stage_two()
        {
            var sim = TestSimulation.PointMass(EarthMu);
            var pad = new Vector3d(0, 0, EarthRadius);
            VehicleState vehicle = sim.Spawn(TestParts.TwoStage(), pad, Vector3d.Zero, QuaternionD.Identity, Situation.Prelaunch);
            Vector3d heldPosition = vehicle.Position;
            double heldTime = sim.Universe.Time;

            // Throttle up on the clamps: nothing is ignited, the vehicle is held exactly (carried with the rotating Earth).
            sim.Input(vehicle, 1, AttitudeMode.StabilityAssist, Vector3d.Zero, 0);
            sim.Steps(10);
            Assert.That(vehicle.Situation, Is.EqualTo(Situation.Prelaunch));
            QuaternionD turned = sim.Frames.BodyFixedToInertial(TestSimulation.Body, sim.Universe.Time)
                                 * sim.Frames.BodyFixedToInertial(TestSimulation.Body, heldTime).Inverse;
            Assert.That(Vector3d.Distance(vehicle.Position, turned.Rotate(heldPosition)), Is.LessThan(1e-6));

            // Stage 1: clamp released and the lower engine lit in the same activation.
            sim.Input(vehicle, 1, AttitudeMode.StabilityAssist, Vector3d.Zero, 1);
            sim.Steps(1);
            Assert.That(vehicle.Situation, Is.EqualTo(Situation.Flying));
            Assert.That(Module<LaunchClampModuleState>(vehicle, TestParts.Clamp).Released, Is.True);
            Assert.That(Module<EngineModuleState>(vehicle, TestParts.EngineS1).Ignited, Is.True);
            Assert.That(Module<EngineModuleState>(vehicle, TestParts.EngineS2).Ignited, Is.False);
            Assert.That(sim.Events.Situations.Count, Is.EqualTo(1));

            sim.Steps(500);
            Assert.That(vehicle.Position.Magnitude, Is.GreaterThan(heldPosition.Magnitude + 100), "stage one lifts off");
            // Stage one burns only its own section's tanks.
            Assert.That(Module<TankModuleState>(vehicle, TestParts.TankS2).Amount, Is.EqualTo(TestParts.TankS2Lox));
            Assert.That(Module<TankModuleState>(vehicle, TestParts.TankS1).Amount, Is.LessThan(TestParts.TankS1Lox));

            // Stage 2: decouple (one new vehicle) and light the upper engine on the half that keeps the pod. Stage one still burns
            // with propellant: the first press only arms the drop (UX return-and-entry §3 rule 4), the second acts.
            sim.Input(vehicle, 1, AttitudeMode.StabilityAssist, Vector3d.Zero, 2);
            sim.Steps(1);
            Assert.That(sim.Universe.Vehicles.Count, Is.EqualTo(1), "armed, not dropped");
            Assert.That(sim.StagingRules.Next(vehicle.Id).ConfirmArmed, Is.True);
            sim.Input(vehicle, 1, AttitudeMode.StabilityAssist, Vector3d.Zero, 3);
            sim.Steps(1);
            Assert.That(sim.Universe.Vehicles.Count, Is.EqualTo(2));
            VehicleState spent = sim.Universe.Vehicles[1];
            Assert.That(vehicle.Parts.Count, Is.EqualTo(3), "pod, upper tank, upper engine");
            Assert.That(spent.Parts.Count, Is.EqualTo(4), "decoupler, lower tank, lower engine, clamp");
            Assert.That(Module<EngineModuleState>(vehicle, TestParts.EngineS2).Ignited, Is.True);
            Assert.That(sim.Universe.ActiveVehicleId, Is.EqualTo(vehicle.Id));
            Assert.That(sim.Events.Separations.Count, Is.EqualTo(1));
            Assert.That(sim.Events.Separations[0].Vehicle, Is.EqualTo(vehicle.Id));
            Assert.That(sim.Events.Separations[0].Separated, Is.EqualTo(spent.Id));

            // The upper stage now drains its own tanks and pulls away from the spent stage.
            double upperLox = Module<TankModuleState>(vehicle, TestParts.TankS2).Amount;
            double gap = Vector3d.Distance(vehicle.Position, spent.Position);
            sim.Steps(50);
            Assert.That(Module<TankModuleState>(vehicle, TestParts.TankS2).Amount, Is.LessThan(upperLox));
            Assert.That(Vector3d.Distance(vehicle.Position, spent.Position), Is.GreaterThan(gap));
            Assert.That(vehicle.CurrentStage, Is.EqualTo(2));
        }
    }
}
