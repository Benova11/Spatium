using NUnit.Framework;
using Spatium.Core.Flight;
using Spatium.Core.Math;
using Spatium.Core.Vehicles;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Core.Flight
{
    public sealed class AttitudeControlTests
    {
        const double Degree = System.Math.PI / 180;

        /// <summary>
        /// Turns the vehicle's nose 90° onto <paramref name="target"/> and records how far the nose ever swings back away
        /// from the target after getting closer (overshoot) and the final error.
        /// </summary>
        static void Turn(VehicleBlueprint blueprint, Vector3d target, double seconds, out double overshoot, out double finalError, out double finalRate)
        {
            TestSimulation sim = TestSimulation.FreeSpace();
            VehicleState vehicle = sim.SpawnFlying(blueprint);
            sim.Input(vehicle, 0, AttitudeMode.HoldDirection, target, 0);

            double closest = double.PositiveInfinity;
            overshoot = 0;
            int steps = (int)(seconds / sim.Settings.FixedStep);
            for (int i = 0; i < steps; i++)
            {
                sim.Steps(1);
                double error = Vector3d.Angle(vehicle.Attitude.Rotate(Vector3d.UnitZ), target);
                closest = System.Math.Min(closest, error);
                overshoot = System.Math.Max(overshoot, error - closest);
            }

            finalError = Vector3d.Angle(vehicle.Attitude.Rotate(Vector3d.UnitZ), target);
            finalRate = vehicle.AngularVelocity.Magnitude;
            TestContext.WriteLine($"overshoot {overshoot / Degree} deg, error {finalError / Degree} deg, rate {finalRate}");
        }

        [Test]
        public void Turns_ninety_degrees_and_settles_without_overshoot()
        {
            // Pod alone: wheels give it a high angular acceleration, so the frequency cap governs.
            Turn(TestParts.PodOnly(), Vector3d.UnitX, 10, out double overshoot, out double error, out double rate);
            Assert.That(overshoot, Is.LessThan(0.1 * Degree), "overshoot");
            Assert.That(error, Is.LessThan(0.01 * Degree), "settled");
            Assert.That(rate, Is.LessThan(1e-4));
        }

        [Test]
        public void Gains_follow_the_vehicle_so_a_heavier_stack_also_settles_without_overshoot()
        {
            // The full two-stage stack is ~50× the pod's transverse inertia on the same wheels: saturated, slow turn.
            Turn(TestParts.TwoStage(), new Vector3d(0, 1, 0), 120, out double overshoot, out double error, out double rate);
            Assert.That(overshoot, Is.LessThan(0.1 * Degree), "overshoot");
            Assert.That(error, Is.LessThan(0.01 * Degree), "settled");
            Assert.That(rate, Is.LessThan(1e-4));
        }
    }
}
