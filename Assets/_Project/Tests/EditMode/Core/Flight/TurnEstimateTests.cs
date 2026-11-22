using NUnit.Framework;
using Spatium.Core.Flight;
using Spatium.Core.Math;
using Spatium.Core.Vehicles;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Core.Flight
{
    /// <summary>
    /// The orient time behind EXEC's engage-by (UX return-and-entry §4; <see cref="IAttitudeAuthority.Turn"/>): the estimate agrees with
    /// the simulated turn — the attitude controller holding the direction until EXEC's ready gate — on the heavy TLI stack and a light
    /// spacecraft, and an impossible turn reads as such.
    /// </summary>
    public sealed class TurnEstimateTests
    {
        static double FlyTurn(TestSimulation sim, VehicleState vehicle, Vector3d direction, double maxSeconds)
        {
            NodeExecutionSettings gate = NodeExecutionSettings.Default;
            double start = sim.Universe.Time;
            int steps = (int)(maxSeconds / sim.Settings.FixedStep);
            for (int i = 0; i < steps; i++)
            {
                double error = Vector3d.Angle(vehicle.Attitude.Rotate(Vector3d.UnitZ), direction);
                if (error < gate.ReadyAttitudeError && vehicle.AngularVelocity.Magnitude < gate.ReadyAngularRate)
                {
                    return sim.Universe.Time - start;
                }

                // As EXEC's ORIENT flies it: the hold flown actively (off rails).
                sim.Inputs.Write(vehicle.Id, new ControlInput(0, 0, 0, 0, AttitudeMode.HoldDirection, direction, vehicle.Commands.LastStageRequestCount).HoldingActively());
                sim.Steps(1);
            }

            return double.PositiveInfinity;
        }

        [TestCase(90.0)]
        [TestCase(150.0)]
        public void The_estimate_matches_the_simulated_turn_of_the_TLI_stack(double degrees)
        {
            TestSimulation sim = TestSimulation.Earth(TestLv9.Catalog());
            VehicleState stack = sim.Factory.Create(TestLv9.UpperStack(TestLv9.Catalog()), new VehiclePlacement(TestBodies.Earth,
                new Spatium.Core.Orbits.StateVector(new Vector3d(TestBodies.EarthRadius + 400e3, 0, 0), new Vector3d(0, 7670, 0)), QuaternionD.Identity, Vector3d.Zero,
                Situation.Flying));
            Vector3d direction = QuaternionD.AxisAngle(Vector3d.UnitX, degrees * MathD.DegreesToRadians).Rotate(stack.Attitude.Rotate(Vector3d.UnitZ));

            TurnEstimate estimate = sim.Authority.Turn(stack.Id, direction);
            double flown = FlyTurn(sim, stack, direction, 3 * 3600.0);
            TestContext.WriteLine($"{degrees}°: estimate {estimate.Time:F0} s at {estimate.PeakRate / MathD.DegreesToRadians:F3} deg/s, flown {flown:F0} s");
            Assert.That(estimate.Possible, Is.True);
            Assert.That(estimate.Angle, Is.EqualTo(degrees * MathD.DegreesToRadians).Within(1e-9));
            Assert.That(estimate.Time, Is.EqualTo(flown).Within(0.05 * flown), "within 5 % of the turn the controller flies");
        }

        [Test]
        public void EXEC_is_refused_after_engage_by_with_the_numbers_and_accepted_before_it()
        {
            TestSimulation sim = TestSimulation.Earth(TestLv9.Catalog());
            // Nose along +X (radial out), prograde along +Y: the burn vector is more than a 90° turn away.
            QuaternionD radial = QuaternionD.LookRotation(Vector3d.UnitX, Vector3d.UnitZ);
            VehicleState stack = sim.Factory.Create(TestLv9.UpperStack(TestLv9.Catalog()), new VehiclePlacement(TestBodies.Earth,
                new Spatium.Core.Orbits.StateVector(new Vector3d(TestBodies.EarthRadius + 400e3, 0, 0), new Vector3d(0, 7670, 0)), radial, Vector3d.Zero,
                Situation.Flying));
            double nodeTime = sim.Universe.Time + 300.0;
            Spatium.Core.Planning.PlanEditResult added = sim.PlanEditor.Add(stack.Id, nodeTime);
            sim.PlanEditor.SetComponents(stack.Id, added.NodeId, 50.0, 0, 0);

            Spatium.Core.Planning.NodeEngage engage = sim.EngageTiming.Engage(stack.Id, 0);
            Assert.That(engage.Known, Is.True);
            Assert.That(engage.Angle, Is.GreaterThan(0.5 * System.Math.PI), "prograde at the node, a quarter orbit and more from the radial nose");
            Assert.That(engage.EngageBy, Is.EqualTo(engage.Ignition - engage.OrientTime - NodeExecutionSettings.Default.EngageMargin).Within(1e-9));
            Assert.That(engage.EngageBy, Is.LessThan(sim.Universe.Time), "a 90° turn of the TLI stack (~6.5 min and more) does not fit in 5 min less 60 s");

            ProgramRefusal refusal = sim.Computer.Availability(stack.Id, FlightProgramId.Execute);
            Assert.That(refusal.Kind, Is.EqualTo(ProgramRefusalKind.TooLateToTurn));
            Assert.That(refusal.Value1, Is.EqualTo(engage.OrientTime).Within(1e-6));
            Assert.That(refusal.Value2, Is.EqualTo(engage.Ignition - sim.Universe.Time).Within(1e-6));

            sim.PlanEditor.Move(stack.Id, added.NodeId, sim.Universe.Time + 3600.0);
            Assert.That(sim.Computer.Availability(stack.Id, FlightProgramId.Execute).IsAvailable, Is.True, "an hour ahead it fits");
        }

        [Test]
        public void A_vehicle_without_attitude_control_cannot_turn()
        {
            TestSimulation sim = TestSimulation.FreeSpace();
            VehicleState plate = sim.SpawnFlying(TestParts.DragPlate());
            Assert.That(sim.Authority.Turn(plate.Id, Vector3d.UnitX).Possible, Is.False);
        }
    }
}
