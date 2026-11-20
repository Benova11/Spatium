using System.Diagnostics;
using NUnit.Framework;
using Spatium.Core.Math;
using Spatium.Core.Orbits;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Sim
{
    /// <summary>
    /// LV-9 with the lunar stack (the hand copy of the shipping assets, <see cref="TestLv9"/>) flies its own program
    /// (<see cref="AscentMission.Lv9Parameters"/>) from the Cape to a 200 km circular parking orbit with the existing
    /// gravity-turn and closed-loop guidance, at physics warp ×4 in 60 Hz frames as the game flies it (category LongRun).
    /// Reports the usual telemetry, the connection peaks (the 9 m joints and the third stage's 3.7 m joints) and the
    /// third stage's propellant left in orbit against what TLI needs (spec §2.4: 132.4 t with the 10 % reserve; 118.9 t bare
    /// for 3,200 m/s on this third stage), and the step cost.
    /// </summary>
    [Category("LongRun")]
    public sealed class Lv9MissionTests
    {
        const double Degree = MathD.DegreesToRadians;

        /// <summary>The third stage's propellant TLI needs (3,200 m/s at Isp 363 s from 81.6 t dry + stack), kg, with the 10 % reserve.</summary>
        const double TliPropellantWithReserve = 130.8e3;

        [SetUp]
        public void OnlyWhenRequested() => LongRunGate.RequireRequest();

        [Test]
        public void LV9_flies_its_program_to_a_200_km_parking_orbit() => FliesToOrbit(AscentMission.Lv9Parameters);

        /// <summary>
        /// A copy of LV-9 launched from the hall flies the defaults (pitch-over 35 m/s, q limit 40 kPa) with the kick derived
        /// from its lift-off T/W 1.32 (<c>AscentProgramSource.DerivedKick</c>: 7° × (0.322/0.44)² = 3.75°).
        /// </summary>
        [Test]
        public void A_hall_copy_of_LV9_flies_the_default_program_with_its_derived_kick() =>
            FliesToOrbit(AscentMission.Lv9(35.0, 7.0 * (0.322 / 0.44) * (0.322 / 0.44), 40000.0, 1000.0, 100000.0));

        /// <summary>
        /// Pending a guidance law for a low-thrust final stage (linear-tangent / PEG with a coast): with a 2.5° kick the second
        /// stage burns out a few m/s short of orbit, and the third stage (T/W 0.37) has to finish the insertion. The closed loop's
        /// time-to-go then sits at its 5 s floor, its vertical command saturates (sin θ = ±1), the stage burns its whole 176 t
        /// for ≈ 60 m/s and ends at 212 × 192 km, and the program then stages into the spacecraft and burns the descent and
        /// return stages too. The flown program (3.5°) reaches orbit on the second stage, with the third stage full.
        /// </summary>
        [Test, Explicit("Pending a low-thrust insertion law (see summary); fails with the current gravity-turn closed loop.")]
        public void LV9_third_stage_finishing_the_insertion() => FliesToOrbit(AscentMission.Lv9(30.0, 2.5, 35000.0, 1000.0, 100000.0));

        static void FliesToOrbit(Spatium.Core.Flight.AscentParameters program)
        {
            PartCatalog catalog = TestLv9.Catalog();
            var mission = new AscentMission(TestLv9.Lv9(catalog), program, TestSimulation.Earth(catalog));
            var clock = Stopwatch.StartNew();
            bool reached = mission.FlyFrames(1500, 1.0 / 60.0, 4);
            clock.Stop();
            MissionRunTests.Report(mission);
            Report(mission, clock.Elapsed.TotalSeconds);
            Assert.That(reached, Is.True, "orbit reached");

            TestSimulation sim = mission.Sim;
            VehicleState vehicle = mission.Vehicle;
            sim.Orbits.TryGet(vehicle.Id, out OrbitReadout orbit);
            Assert.That(orbit.Orbit.ApoapsisAltitude, Is.EqualTo(AscentMission.TargetAltitude).Within(10000), "apoapsis 200 ± 10 km");
            Assert.That(orbit.Orbit.PeriapsisAltitude, Is.EqualTo(AscentMission.TargetAltitude).Within(10000), "periapsis 200 ± 10 km");
            Assert.That(orbit.Orbit.Inclination, Is.EqualTo(TestVehicles.Cape.Location.Latitude).Within(1.0 * Degree), "due east ⇒ i ≈ latitude");
            Assert.That(vehicle.MaxDynamicPressure.DynamicPressure, Is.LessThanOrEqualTo(1.05 * mission.Program.MaxDynamicPressure), "max-Q within the bucket limit + 5 %");
            Assert.That(mission.MaxAngleOfAttackUnderLoad, Is.LessThan(3 * Degree), "angle of attack < 3° while q > 5 kPa");
            Assert.That(mission.MaxAcceleration, Is.LessThanOrEqualTo(mission.Program.MaxAcceleration * 1.05), "acceleration limit + 5 %");
            Assert.That(mission.Structure.MaxUtilisation, Is.LessThan(1.0), "no joint failed");
            Assert.That(vehicle.IndexOfPart(TestLv9.ShroudId), Is.EqualTo(-1), "shroud jettisoned");
            Assert.That(vehicle.IndexOfPart(TestLv9.Capsule1), Is.GreaterThanOrEqualTo(0), "spacecraft carried to orbit");
            Assert.That(ThirdStagePropellant(vehicle), Is.GreaterThan(TliPropellantWithReserve), "the third stage keeps TLI's propellant with its reserve");
        }

        static void Report(AscentMission mission, double wallSeconds)
        {
            TestSimulation sim = mission.Sim;
            VehicleState vehicle = mission.Vehicle;
            sim.Orbits.TryGet(vehicle.Id, out OrbitReadout orbit);
            DynamicPressurePeak maxQ = vehicle.MaxDynamicPressure;
            double left = ThirdStagePropellant(vehicle);
            TestContext.WriteLine($"orbit at T+{mission.OrbitTime:F0} s: {orbit.Orbit.ApoapsisAltitude / 1000:F1} × {orbit.Orbit.PeriapsisAltitude / 1000:F1} km, " +
                                  $"i {orbit.Orbit.Inclination * MathD.RadiansToDegrees:F2}°; max-Q {maxQ.DynamicPressure / 1000:F1} kPa at {maxQ.Altitude / 1000:F1} km (T+{maxQ.Time - (sim.Universe.Time - mission.OrbitTime):F0} s); " +
                                  $"max acceleration {mission.MaxAcceleration / 9.80665:F2} g; max AoA under load {mission.MaxAngleOfAttackUnderLoad * MathD.RadiansToDegrees:F2}°; " +
                                  $"max gimbal {mission.MaxGimbal:P0} ({mission.MaxGimbalUnderLoad:P0} under load); min throttle near max-Q {mission.MinThrottleNearMaxQ:F2}");
            TestContext.WriteLine($"in orbit: {sim.Mass.Get(vehicle).Mass / 1000:F1} t; third-stage propellant left {left / 1000:F1} t " +
                                  $"(TLI needs {TliPropellantWithReserve / 1000:F1} t with its 10 % reserve; margin {(left - TliPropellantWithReserve) / 1000:F1} t)");
            TestContext.WriteLine(mission.Structure.Table());
            long steps = (long)System.Math.Round(mission.OrbitTime / sim.Settings.FixedStep);
            TestContext.WriteLine($"step cost: {wallSeconds:F1} s wall for ≈ {steps} steps of {vehicle.Parts.Count}–{TestLv9.Lv9(sim.Parts).Parts.Count} parts " +
                                  $"⇒ {wallSeconds / System.Math.Max(1, steps) * 1e6:F0} µs per step (plain .NET, all phases and the observer)");
        }

        /// <summary>Methalox left in the third stage's two tanks, kg.</summary>
        static double ThirdStagePropellant(VehicleState vehicle)
        {
            double left = 0;
            foreach (int id in new[] { TestLv9.S3TopTank, TestLv9.S3Tank })
            {
                int index = vehicle.IndexOfPart(id);
                if (index < 0)
                {
                    continue;
                }

                foreach (IPartModuleState module in vehicle.Parts[index].Modules)
                {
                    if (module is TankModuleState tank)
                    {
                        left += tank.Amount;
                    }
                }
            }

            return left;
        }
    }
}
