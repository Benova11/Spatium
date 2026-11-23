using System.Collections.Generic;
using NUnit.Framework;
using Spatium.Core.Flight;
using Spatium.Core.Math;
using Spatium.Core.Vehicles;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Core.Flight
{
    /// <summary>Gimbal allocation: a demand within reach is delivered exactly on every axis, and gimbals alone control a slew.</summary>
    public sealed class TorqueAllocationTests
    {
        const double Degree = System.Math.PI / 180;

        /// <summary>The test launcher's first stage without the capsule: tank + nine gimballed engines, no reaction wheels.</summary>
        static VehicleBlueprint NineEngineStage()
        {
            var parts = new List<PartPlacement> { TestParts.Root(TestVehicles.S1Tank, "lv-s1-tank") };
            var engines = new List<int>();
            for (int i = 0; i < TestVehicles.S1Engines; i++)
            {
                double angle = MathD.TwoPi * (i - 1) / (TestVehicles.S1Engines - 1);
                Vector3d at = i == 0 ? new Vector3d(0, 0, -21.25) : new Vector3d(1.25 * System.Math.Cos(angle), 1.25 * System.Math.Sin(angle), -21.25);
                parts.Add(new PartPlacement(TestVehicles.FirstS1Engine + i, "lv-s1-engine", TestVehicles.S1Tank, "top", "bottom", at, QuaternionD.Identity));
                engines.Add(TestVehicles.FirstS1Engine + i);
            }

            return new VehicleBlueprint("Nine", parts, new[] { new BlueprintStage(engines) });
        }

        /// <summary>The exact torque of the deflected thrust (as Propulsion applies it) minus the undeflected one.</summary>
        static Vector3d GimbalTorque(TestSimulation sim, VehicleState vehicle, Vector3d com)
        {
            Vector3d sum = Vector3d.Zero;
            foreach (PartState part in vehicle.Parts)
            {
                PartDefinition definition = sim.Parts.Get(part.DefinitionId);
                for (int m = 0; m < definition.Modules.Count; m++)
                {
                    if (definition.Modules[m] is EngineModuleDefinition engine && part.Modules[m] is EngineModuleState state && state.CurrentThrust > 0)
                    {
                        QuaternionD gimbal = QuaternionD.AxisAngle(Vector3d.UnitX, state.GimbalX * engine.GimbalRange)
                                             * QuaternionD.AxisAngle(Vector3d.UnitY, state.GimbalY * engine.GimbalRange);
                        Vector3d deflected = part.Rotation.Rotate(gimbal.Rotate(Vector3d.UnitZ)) * state.CurrentThrust;
                        Vector3d straight = part.Rotation.Rotate(Vector3d.UnitZ) * state.CurrentThrust;
                        sum += Vector3d.Cross(part.Position - com, deflected - straight);
                    }
                }
            }

            return sum;
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        public void Gimbals_alone_deliver_the_demanded_torque_on_each_axis(int axis)
        {
            TestSimulation sim = TestSimulation.FreeSpace();
            VehicleState vehicle = sim.SpawnFlying(NineEngineStage());
            foreach (PartState part in vehicle.Parts)
            {
                foreach (IPartModuleState module in part.Modules)
                {
                    if (module is EngineModuleState engine)
                    {
                        engine.Ignited = true;
                        engine.CurrentThrust = TestVehicles.S1Thrust;
                    }
                }
            }

            var actuators = sim.Actuators;
            MassProperties mp = sim.Mass.Get(vehicle);
            Vector3d available = actuators.AvailableTorque(vehicle, in mp);
            double reach = axis == 0 ? available.X : axis == 1 ? available.Y : available.Z;
            Assert.That(reach, Is.GreaterThan(0), "authority on this axis (roll from the engine ring)");

            // A third of the axis's reach (small deflections: the first-order model holds to well under 1 %).
            Vector3d demand = (axis == 0 ? Vector3d.UnitX : axis == 1 ? Vector3d.UnitY : Vector3d.UnitZ) * (reach / 3);
            actuators.Apply(vehicle, in mp, demand, new Spatium.Core.Simulation.StepContext(0, 0.02, 0));
            Vector3d delivered = GimbalTorque(sim, vehicle, mp.CentreOfMass);
            TestContext.WriteLine($"axis {axis}: reach {reach:E3} N·m, demand {demand}, delivered {delivered}");

            Assert.That(Vector3d.Distance(delivered, demand) / demand.Magnitude, Is.LessThan(0.01), "delivered = demanded, cross-axis included");
            Assert.That(vehicle.Forces.Torque.Magnitude, Is.EqualTo(0), "no wheels on this stage");

            // The reach is real: the full reach puts one command exactly at its limit.
            actuators.Apply(vehicle, in mp, demand * 3, new Spatium.Core.Simulation.StepContext(0, 0.02, 0));
            double largest = 0;
            foreach (PartState part in vehicle.Parts)
            {
                foreach (IPartModuleState module in part.Modules)
                {
                    if (module is EngineModuleState engine)
                    {
                        largest = System.Math.Max(largest, System.Math.Max(System.Math.Abs(engine.GimbalX), System.Math.Abs(engine.GimbalY)));
                    }
                }
            }

            Assert.That(largest, Is.EqualTo(1.0).Within(1e-9));
        }

        [Test]
        public void A_twenty_degree_slew_under_thrust_on_gimbals_alone_settles_without_overshoot()
        {
            TestSimulation sim = TestSimulation.FreeSpace();
            VehicleState vehicle = sim.SpawnFlying(NineEngineStage());
            var target = new Vector3d(System.Math.Sin(20 * Degree), 0, System.Math.Cos(20 * Degree));
            sim.Input(vehicle, 1, AttitudeMode.HoldDirection, target, 1);

            double closest = double.PositiveInfinity, overshoot = 0;
            for (int i = 0; i < 40 / sim.Settings.FixedStep; i++)
            {
                sim.Steps(1);
                double error = Vector3d.Angle(vehicle.Attitude.Rotate(Vector3d.UnitZ), target);
                closest = System.Math.Min(closest, error);
                overshoot = System.Math.Max(overshoot, error - closest);
            }

            double finalError = Vector3d.Angle(vehicle.Attitude.Rotate(Vector3d.UnitZ), target);
            TestContext.WriteLine($"overshoot {overshoot / Degree:F4}°, final error {finalError / Degree:F4}°, rate {vehicle.AngularVelocity.Magnitude:E2}");
            Assert.That(overshoot, Is.LessThan(0.01 * 20 * Degree), "< 1 % overshoot");
            Assert.That(finalError, Is.LessThan(0.05 * Degree), "settled");
        }
    }
}
