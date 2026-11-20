using System.Collections.Generic;
using NUnit.Framework;
using Spatium.Core.Math;
using Spatium.Core.Orbits;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;
using Spatium.Tests.EditMode.Core;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Sim
{
    /// <summary>
    /// The Sprint-1 mission, headless (category LongRun): pad → closed-loop ascent → 200 km circular orbit → one orbit at
    /// ×100,000. Vacuum physics (no drag yet). Flown by the two-stage test launcher and by the shipping LV-1's numbers.
    /// <para>Figures: vacuum Δv to a 200 km orbit from 28.5° N due east is ≈ 7.79 km/s orbital − 0.41 km/s from the
    /// Earth's rotation + gravity losses; the bound of 9.0 km/s leaves gravity losses ≈ 1.6 km/s.</para>
    /// </summary>
    [Category("LongRun")]
    public sealed class MissionRunTests
    {
        const double G0 = 9.80665;

        [Test]
        public void Test_launcher_flies_to_a_200_km_circular_orbit_and_warps_one_orbit_on_Kepler()
        {
            var mission = new AscentMission();
            FlyAndAssert(mission, new[] { "liftoff", "booster flame-out", "upper ignition", "separation" }, TestVehicles.FirstS1Engine, TestVehicles.S2Engine);
            WarpOneOrbit(mission);
        }

        [Test]
        public void LV1_flies_to_a_200_km_circular_orbit_and_warps_one_orbit_on_Kepler()
        {
            var mission = new AscentMission(TestVehicles.Lv1());
            FlyAndAssert(mission, new[] { "liftoff", "booster flame-out", "separation", "upper ignition", "separation" },
                TestVehicles.Lv1FirstBooster, TestVehicles.Lv1UpperEngine);
            Assert.That(mission.Vehicle.IndexOfPart(TestVehicles.Lv1Fairing), Is.EqualTo(-1), "fairing jettisoned");
            Assert.That(mission.Vehicle.IndexOfPart(TestVehicles.Lv1PayloadId), Is.GreaterThanOrEqualTo(0), "payload carried to orbit");
            WarpOneOrbit(mission);
        }

        static void FlyAndAssert(AscentMission mission, string[] sequence, int booster, int upperEngine)
        {
            TestSimulation sim = mission.Sim;
            VehicleState vehicle = mission.Vehicle;
            bool reached = mission.FlyToOrbit(1500);
            TestContext.WriteLine(mission.Table.ToString());
            Assert.That(reached, Is.True, "orbit reached");

            Assert.That(sim.Orbits.TryGet(vehicle.Id, out OrbitReadout orbit), Is.True);
            double ap = orbit.Orbit.ApoapsisAltitude, pe = orbit.Orbit.PeriapsisAltitude;
            double left = mission.PropellantLeft();
            TestContext.WriteLine(
                $"orbit at T+{mission.OrbitTime:F1} s: Ap {ap / 1000:F2} km, Pe {pe / 1000:F2} km, i {orbit.Orbit.Inclination * MathD.RadiansToDegrees:F3}°; " +
                $"Δv used {mission.DeltaVUsed:F0} m/s; max accel {mission.MaxAcceleration / G0:F3} g; " +
                $"mass {mission.StartMass / 1000:F1} t → {sim.Mass.Get(vehicle).Mass / 1000:F2} t; propellant left {left / 1000:F2} t");

            Assert.That(ap, Is.EqualTo(AscentMission.TargetAltitude).Within(10000), "apoapsis 200 ± 10 km");
            Assert.That(pe, Is.EqualTo(AscentMission.TargetAltitude).Within(10000), "periapsis 200 ± 10 km");
            Assert.That(ap - pe, Is.LessThan(20000), "circular: Ap − Pe < 20 km");
            Assert.That(mission.DeltaVUsed, Is.LessThan(9000), "vacuum Δv used < 9.0 km/s");
            Assert.That(mission.MaxAcceleration, Is.LessThanOrEqualTo(AscentMission.Parameters.MaxAcceleration * 1.05), "acceleration limit + 5 %");
            Assert.That(orbit.Orbit.Inclination, Is.EqualTo(TestVehicles.Cape.Location.Latitude).Within(1.0 * MathD.DegreesToRadians), "due east ⇒ i ≈ latitude");
            Assert.That(left, Is.GreaterThan(0), "propellant to spare");
            AssertSequence(sim, vehicle, sequence, booster, upperEngine);
        }

        static void WarpOneOrbit(AscentMission mission)
        {
            TestSimulation sim = mission.Sim;
            VehicleState vehicle = mission.Vehicle;

            // Debris first: spent pieces keep the universe off rails until they have hit the ground; then the orbiter's hold
            // settles (pointing and rate within the rails tolerances) and it goes on rails.
            sim.StepUntil(() => AllDebrisDown(sim, vehicle) && vehicle.Situation == Situation.Coasting, 400000);
            Assert.That(sim.Rails.AllOnRails(sim.Universe), Is.True, "everything on rails");

            // One orbit at ×100,000 against the Kepler prediction.
            sim.Orbits.TryGet(vehicle.Id, out OrbitReadout orbit);
            double t0 = sim.Universe.Time;
            StateVector start = vehicle.State;
            double period = orbit.Orbit.Period;
            sim.Clock.RequestWarpRate(100000);
            while (sim.Universe.Time - t0 < period)
            {
                sim.Coordinator.Advance(System.Math.Min(1.0 / 60.0, (t0 + period - sim.Universe.Time) / 100000.0));
            }

            StateVector kepler = sim.OrbitMath.Propagate(start, TestBodies.EarthMu, sim.Universe.Time - t0);
            double positionError = Vector3d.Distance(vehicle.Position, kepler.Position) / kepler.Position.Magnitude;
            double velocityError = Vector3d.Distance(vehicle.Velocity, kepler.Velocity) / kepler.Velocity.Magnitude;
            TestContext.WriteLine($"one orbit ({period:F1} s) at ×{sim.Clock.WarpRate}: relative error r {positionError:E2}, v {velocityError:E2}");
            Assert.That(sim.Clock.WarpRate, Is.EqualTo(100000));
            Assert.That(positionError, Is.LessThan(1e-9));
            Assert.That(velocityError, Is.LessThan(1e-9));
            Assert.That(Vector3d.Distance(vehicle.Position, start.Position), Is.LessThan(1e-3 * start.Position.Magnitude), "back where it started");
        }

        static bool AllDebrisDown(TestSimulation sim, VehicleState orbiter)
        {
            foreach (VehicleState vehicle in sim.Universe.Vehicles)
            {
                if (vehicle != orbiter && vehicle.Situation != Situation.Destroyed)
                {
                    return false;
                }
            }

            return true;
        }

        static void AssertSequence(TestSimulation sim, VehicleState vehicle, string[] expected, int booster, int upperEngine)
        {
            var sequence = new List<string>();
            foreach (object e in sim.Events.All)
            {
                switch (e)
                {
                    case SituationChanged s when s.Vehicle == vehicle.Id && s.From == Situation.Prelaunch:
                        sequence.Add("liftoff");
                        break;
                    case EngineStateChanged en when en.Change == EngineEvent.FlamedOut && en.PartInstanceId == booster:
                        sequence.Add("booster flame-out");
                        break;
                    case StageSeparated _:
                        sequence.Add("separation");
                        break;
                    case EngineStateChanged en when en.Change == EngineEvent.Ignited && en.PartInstanceId == upperEngine:
                        sequence.Add("upper ignition");
                        break;
                }
            }

            TestContext.WriteLine("sequence: " + string.Join(" → ", sequence));
            Assert.That(sequence, Is.EqualTo(expected));
            foreach (StageSeparated separation in sim.Events.Separations)
            {
                Assert.That(separation.Vehicle, Is.EqualTo(vehicle.Id), "the orbiter keeps its id");
            }
        }
    }
}
