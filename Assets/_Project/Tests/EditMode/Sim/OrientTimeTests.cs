using System.Collections.Generic;
using NUnit.Framework;
using Spatium.Core.Atmosphere;
using Spatium.Core.Flight;
using Spatium.Core.Math;
using Spatium.Core.Propulsion;
using Spatium.Core.Vehicles;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Sim
{
    /// <summary>
    /// ORIENT per mission phase (flight-dynamics brief M5 finding 8; category LongRun): each configuration the lunar mission
    /// turns in a coast — the post-ascent stack (second-stage remains, third stage, spacecraft), the spacecraft, the return stage,
    /// the capsule — starts at rest and is commanded 90° off its nose; the time to EXEC's ready gate (0.1°, 0.005 rad/s) is
    /// measured and set against <see cref="IAttitudeAuthority.OrientTime"/>'s forecast. Acceptance: the post-ascent stack (TLI)
    /// within 3.5 min, every configuration within 3.5 min, no overshoot past 1°, and the forecast within 10 % of the flight.
    /// </summary>
    [Category("LongRun")]
    public sealed class OrientTimeTests
    {
        const double Degree = MathD.DegreesToRadians;

        /// <summary>The second stage's propellant left in the parking orbit (≈ 106 m/s on 373 t), kg.</summary>
        const double SecondStagePropellantInOrbit = 16000;

        [SetUp]
        public void OnlyWhenRequested() => LongRunGate.RequireRequest();

        [TestCase("post-ascent stack (TLI)")]
        [TestCase("spacecraft (MCC, LOI, descent)")]
        [TestCase("return stage (TEI, return MCC)")]
        [TestCase("capsule (entry)")]
        public void A_ninety_degree_turn_reaches_the_ready_gate_within_three_and_a_half_minutes(string configuration)
        {
            PartCatalog catalog = TestLv9.Catalog();
            var sim = new TestSimulation(new PointMassGravity(0), new VacuumAtmosphere(), new VacuumAmbient(), new NoTerrain(), catalog);
            VehicleState vehicle = sim.SpawnFlying(Blueprint(catalog, configuration));
            if (configuration.StartsWith("post-ascent"))
            {
                DrainSecondStage(vehicle);
            }

            MassProperties mass = sim.Mass.Get(vehicle);
            double forecast = sim.Authority.OrientTime(vehicle.Id, 90 * Degree);
            Vector3d target = vehicle.Attitude.Rotate(Vector3d.UnitX);
            sim.Input(vehicle, 0, AttitudeMode.HoldDirection, target, 0);
            double closest = double.PositiveInfinity, overshoot = 0, peakRate = 0;
            int steps = sim.StepUntil(() =>
            {
                double error = Vector3d.Angle(vehicle.Attitude.Rotate(Vector3d.UnitZ), target);
                closest = System.Math.Min(closest, error);
                overshoot = System.Math.Max(overshoot, error - closest);
                peakRate = System.Math.Max(peakRate, vehicle.AngularVelocity.Magnitude);
                return error < NodeExecutionSettings.Default.ReadyAttitudeError && vehicle.AngularVelocity.Magnitude < NodeExecutionSettings.Default.ReadyAngularRate;
            }, 60000);
            double seconds = steps * sim.Settings.FixedStep;
            Vector3d available = sim.Actuators.AvailableTorque(vehicle, in mass);
            TestContext.WriteLine($"{configuration}: {mass.Mass / 1000:F1} t, I {mass.Inertia.M00:E2} / {mass.Inertia.M11:E2} / {mass.Inertia.M22:E2} kg·m², " +
                                  $"torque {available.X / 1000:F2} / {available.Y / 1000:F2} / {available.Z / 1000:F2} kN·m; 90° to the ready gate in {seconds:F0} s " +
                                  $"(forecast {forecast:F0} s), peak rate {peakRate / Degree:F2}°/s, overshoot {overshoot / Degree:F3}°");
            Assert.That(seconds, Is.LessThanOrEqualTo(210), "90° within 3.5 min");
            Assert.That(overshoot, Is.LessThan(1 * Degree), "no overshoot past 1°");
            Assert.That(forecast, Is.EqualTo(seconds).Within(10).Percent, "the forecast within 10 % of the flight");
        }

        static VehicleBlueprint Blueprint(PartCatalog catalog, string configuration)
        {
            VehicleBlueprint full = TestLv9.Lv9(catalog);
            var keep = new HashSet<int>();
            foreach (PartPlacement part in full.Parts)
            {
                int id = part.InstanceId;
                bool firstStage = id == TestLv9.S1Mount || id == TestLv9.Interstage || (id >= TestLv9.FirstS1Tank && id < TestLv9.FirstS1Tank + TestLv9.FirstStageTanks)
                                  || id >= TestLv9.FirstS1Engine;
                bool secondStage = id == TestLv9.S2Mount || id == TestLv9.Adapter || (id >= TestLv9.FirstS2Tank && id < TestLv9.FirstS2Tank + TestLv9.SecondStageTanks)
                                   || (id >= TestLv9.FirstS2Engine && id < TestLv9.FirstS2Engine + TestLv9.SecondStageEngineNodes.Length);
                bool thirdStage = id == TestLv9.Decoupler || id == TestLv9.S3TopTank || id == TestLv9.S3Tank || id == TestLv9.S3Engine;
                bool lander = id == TestLv9.Lander || id == TestLv9.DescentEngine || (id >= TestLv9.FirstLeg && id < TestLv9.FirstLeg + 4);
                bool capsule = id == TestLv9.Capsule1 || id == TestLv9.HeatShield;
                bool include = configuration.StartsWith("post-ascent") ? !firstStage && id != TestLv9.ShroudId
                    : configuration.StartsWith("spacecraft") ? !firstStage && !secondStage && !thirdStage && id != TestLv9.ShroudId
                    : configuration.StartsWith("return") ? !firstStage && !secondStage && !thirdStage && !lander && id != TestLv9.ShroudId
                    : capsule;
                if (include)
                {
                    keep.Add(id);
                }
            }

            var parts = new List<PartPlacement>();
            foreach (PartPlacement part in full.Parts)
            {
                if (keep.Contains(part.InstanceId))
                {
                    parts.Add(part);
                }
            }

            return new VehicleBlueprint(configuration, parts, new BlueprintStage[0]);
        }

        static void DrainSecondStage(VehicleState vehicle)
        {
            double share = SecondStagePropellantInOrbit / (TestLv9.SecondStageTanks * TestLv9.NineMetreSectionPropellant);
            foreach (PartState part in vehicle.Parts)
            {
                if (part.InstanceId < TestLv9.FirstS2Tank || part.InstanceId >= TestLv9.FirstS2Tank + TestLv9.SecondStageTanks)
                {
                    continue;
                }

                foreach (IPartModuleState module in part.Modules)
                {
                    if (module is TankModuleState tank)
                    {
                        tank.Amount *= share;
                    }
                }
            }

            vehicle.MassCache.Valid = false;
        }
    }
}
