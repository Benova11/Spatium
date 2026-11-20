using System.Collections.Generic;
using NUnit.Framework;
using Spatium.Core.Flight;
using Spatium.Core.Math;
using Spatium.Core.Orbits;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;
using Spatium.Tests.EditMode.Core;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Sim
{
    /// <summary>
    /// The Sprint-1 mission, headless (category LongRun): pad → scripted ascent → orbit → one orbit at ×100,000.
    /// Vacuum physics (no drag yet).
    /// </summary>
    [Category("LongRun")]
    public sealed class MissionRunTests
    {
        const double G0 = 9.80665;

        [Test]
        public void Scripted_ascent_from_the_Cape_reaches_orbit_and_warps_one_orbit_on_Kepler()
        {
            var mission = new AscentMission();
            TestSimulation sim = mission.Sim;
            VehicleState vehicle = mission.Vehicle;
            double startMass = vehicle.Mass;

            Assert.That(mission.FlyToOrbit(1500), Is.True, "orbit reached\n" + mission.Table);
            TestContext.WriteLine(mission.Table.ToString());

            Assert.That(sim.Orbits.TryGet(vehicle.Id, out OrbitReadout orbit), Is.True);
            double ap = orbit.Orbit.ApoapsisAltitude, pe = orbit.Orbit.PeriapsisAltitude;
            TestContext.WriteLine(
                $"orbit at T+{mission.OrbitTime:F1} s: Ap {ap / 1000:F2} km, Pe {pe / 1000:F2} km, i {orbit.Orbit.Inclination * MathD.RadiansToDegrees:F3}°; " +
                $"Δv used {mission.DeltaVUsed:F0} m/s; max accel {mission.MaxAcceleration / G0:F2} g; mass {startMass / 1000:F1} t → {vehicle.Mass / 1000:F2} t");

            Assert.That(pe, Is.GreaterThanOrEqualTo(180000), "periapsis ≥ 180 km");
            Assert.That(ap, Is.LessThan(300000), "apoapsis near the 200 km target");
            Assert.That(orbit.Orbit.Inclination, Is.EqualTo(TestVehicles.Cape.Location.Latitude).Within(1.0 * MathD.DegreesToRadians), "due east ⇒ i ≈ latitude");
            Assert.That(mission.MaxAcceleration, Is.LessThan(6 * G0), "max acceleration < 6 g");
            Assert.That(mission.OrbitTime, Is.InRange(300.0, 1200.0), "elapsed time to orbit");
            AssertPropellantLeft(vehicle);
            AssertStagingSequence(sim, vehicle);

            // Debris first: the spent stage keeps the universe off rails until it has hit the ground.
            VehicleState spent = sim.Universe.Vehicles[1];
            sim.StepUntil(() => spent.Situation == Situation.Destroyed, 200000);
            sim.Steps(5);
            Assert.That(vehicle.Situation, Is.EqualTo(Situation.Coasting), "the orbiter is on rails");

            // One orbit at ×100,000 against the Kepler prediction.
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

        static void AssertPropellantLeft(VehicleState vehicle)
        {
            double left = 0;
            foreach (PartState part in vehicle.Parts)
            {
                foreach (IPartModuleState module in part.Modules)
                {
                    if (module is TankModuleState tank)
                    {
                        Assert.That(tank.Amount, Is.GreaterThanOrEqualTo(0));
                        left += tank.Amount;
                    }
                }
            }

            TestContext.WriteLine($"second-stage propellant left: {left / 1000:F2} t");
        }

        static void AssertStagingSequence(TestSimulation sim, VehicleState vehicle)
        {
            var sequence = new List<string>();
            foreach (object e in sim.Events.All)
            {
                switch (e)
                {
                    case SituationChanged s when s.Vehicle == vehicle.Id && s.From == Situation.Prelaunch:
                        sequence.Add("liftoff");
                        break;
                    case EngineStateChanged en when en.Change == EngineEvent.FlamedOut && en.PartInstanceId == TestVehicles.FirstS1Engine:
                        sequence.Add("S1 flame-out");
                        break;
                    case StageSeparated sep:
                        sequence.Add("separation");
                        break;
                    case EngineStateChanged en when en.Change == EngineEvent.Ignited && en.PartInstanceId == TestVehicles.S2Engine:
                        sequence.Add("S2 ignition");
                        break;
                }
            }

            TestContext.WriteLine("sequence: " + string.Join(" → ", sequence));
            Assert.That(sequence, Is.EqualTo(new[] { "liftoff", "S1 flame-out", "S2 ignition", "separation" }));
            Assert.That(sim.Events.Separations.Count, Is.EqualTo(1));
            Assert.That(sim.Events.Separations[0].Vehicle, Is.EqualTo(vehicle.Id), "the orbiter keeps its id");
        }
    }
}
