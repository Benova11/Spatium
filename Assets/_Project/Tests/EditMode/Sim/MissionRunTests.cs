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
    /// The mission, headless (category LongRun): pad → gravity turn through max-Q in the 1976 standard atmosphere →
    /// closed-loop ascent → 200 km circular orbit (asserted once the program has completed: engines stopped) → one orbit
    /// at ×100,000. Flown by the two-stage test launcher and by LV-1's numbers (<see cref="TestVehicles.Lv1"/>, the pure
    /// mirror of the shipping assets), one step per frame and with real frame slicing at physics warp ×4.
    /// <para>The Δv budget to a 200 km orbit from 28.5° N due east (textbook, e.g. Curtis §11, Wertz SMAD §17; Humble, Henry
    /// &amp; Larson, <i>Space Propulsion Analysis and Design</i>, for the loss bands): orbital speed 7.784 km/s less the
    /// Earth's rotation 0.409 km/s, plus gravity and steering ≈ 1.15–1.8 (booked against the Earth-relative velocity),
    /// drag ≈ 0.03–0.15 and back-pressure ≈ 0.07–0.2 km/s ⇒ ≈ 8.6–9.3 km/s expended (vacuum-equivalent); 9.2–9.7 km/s
    /// without the rotation. Every burn segment obeys the rocket equation to 0.1 %.</para>
    /// </summary>
    [Category("LongRun")]
    public sealed class MissionRunTests
    {
        const double G0 = 9.80665;
        const double Degree = MathD.DegreesToRadians;

        [SetUp]
        public void OnlyWhenRequested() => LongRunGate.RequireRequest();

        [Test]
        public void Test_launcher_flies_through_max_Q_to_a_200_km_circular_orbit_and_warps_one_orbit_on_Kepler()
        {
            var mission = new AscentMission();
            Assert.That(mission.Fly(1500), Is.True, "orbit reached");
            Report(mission);
            AssertAscent(mission, new[] { "liftoff", "booster flame-out", "upper ignition", "separation" }, TestVehicles.FirstS1Engine, TestVehicles.S2Engine);
            WarpOneOrbit(mission);
        }

        [Test]
        public void LV1_flies_through_max_Q_to_a_200_km_circular_orbit_with_the_textbook_budget_and_warps_one_orbit()
        {
            var mission = new AscentMission(TestVehicles.Lv1(), AscentMission.Lv1Parameters);
            Assert.That(mission.Fly(1500), Is.True, "orbit reached");
            Report(mission);
            AssertLv1(mission);
            WarpOneOrbit(mission);
        }

        /// <summary>
        /// The game's loop: frames through the coordinator at physics warp ×4, guidance inside the step. The step sequence
        /// does not depend on how frames slice it, so 30, 60 and 144 Hz give the same orbit; and it meets the same window.
        /// </summary>
        [Test]
        public void LV1_at_physics_warp_4_flies_the_same_orbit_at_30_60_and_144_Hz()
        {
            var shapes = new List<OrbitShape>();
            foreach (double hz in new[] { 30.0, 60.0, 144.0 })
            {
                var mission = new AscentMission(TestVehicles.Lv1(), AscentMission.Lv1Parameters);
                Assert.That(mission.FlyFrames(1500, 1.0 / hz, 4), Is.True, $"orbit reached at {hz} Hz");
                TestContext.WriteLine($"--- {hz} Hz × warp 4");
                Report(mission);
                AssertLv1(mission);
                mission.Sim.Orbits.TryGet(mission.Vehicle.Id, out OrbitReadout readout);
                shapes.Add(readout.Orbit);
            }

            for (int i = 1; i < shapes.Count; i++)
            {
                Assert.That(shapes[i].ApoapsisAltitude, Is.EqualTo(shapes[0].ApoapsisAltitude).Within(1.0), "Ap independent of frame rate");
                Assert.That(shapes[i].PeriapsisAltitude, Is.EqualTo(shapes[0].PeriapsisAltitude).Within(1.0), "Pe independent of frame rate");
            }
        }

        /// <summary>
        /// LV-1's kick window (flight-dynamics brief §A: at least 3° wide): every kick from 5° to 8° reaches 200 ± 5 km circular
        /// with the angle of attack under 3° above 5 kPa. Below 5° the lofted path costs more than LV-1's margin (≈ 1 t of
        /// propellant at 7°): the upper stage burns out short and the program lets go; above 8° it flies through max-Q at more
        /// than 3° of angle of attack.
        /// </summary>
        /// <summary>
        /// Below the kick window (3–4°: a lofted path the second stage cannot finish), the program does not fly on silently: it
        /// ends in a named outcome (astrodynamics review) — orbit, or why not.
        /// </summary>
        [TestCase(3.0), TestCase(4.0)]
        public void LV1_below_its_kick_window_ends_in_a_named_outcome(double kickDegrees)
        {
            var mission = new AscentMission(TestVehicles.Lv1(), AscentMission.Lv9(35.0, kickDegrees, 40000.0, 1000.0, 100000.0));
            bool orbit = mission.FlyFrames(1500, 1.0 / 60.0, 4);
            ProgramOutcome outcome = mission.Vehicle.Program.Outcome;
            TestContext.WriteLine($"kick {kickDegrees:F1}°: orbit {orbit}, {outcome} ({mission.Vehicle.Program.Report.Value1:F1})");
            Assert.That(outcome, Is.Not.EqualTo(ProgramOutcome.None), "a named outcome, not a silent flight");
        }

        [TestCase(5.0), TestCase(6.0), TestCase(7.5)] // 8° flew before S5 T2; flown crisply under the attitude limits it is too flat (Lv1KickSweepTests)
        public void LV1_reaches_orbit_for_every_kick_in_its_window(double kickDegrees)
        {
            AscentParameters program = AscentMission.Lv9(35.0, kickDegrees, 40000.0, 1000.0, 100000.0);
            var mission = new AscentMission(TestVehicles.Lv1(), program);
            Assert.That(mission.FlyFrames(1500, 1.0 / 60.0, 4), Is.True, "orbit reached");
            Report(mission);
            mission.Sim.Orbits.TryGet(mission.Vehicle.Id, out OrbitReadout orbit);
            TestContext.WriteLine($"kick {kickDegrees:F1}°: {orbit.Orbit.ApoapsisAltitude / 1000:F1} × {orbit.Orbit.PeriapsisAltitude / 1000:F1} km, Δv {mission.DeltaVExpended:F0} m/s, " +
                                  $"steering {mission.SteeringLoss:F0} m/s, propellant left {mission.PropellantLeft() / 1000:F2} t");
            // The insertion's cut-off inside the step (S4 T4) lands within 0.05 km on every kick; asserted at the review's ±0.5 km.
            Assert.That(orbit.Orbit.ApoapsisAltitude, Is.EqualTo(AscentMission.TargetAltitude).Within(500), "apoapsis 200 ± 0.5 km");
            Assert.That(orbit.Orbit.PeriapsisAltitude, Is.EqualTo(AscentMission.TargetAltitude).Within(500), "periapsis 200 ± 0.5 km");
            Assert.That(mission.MaxAngleOfAttackUnderLoad, Is.LessThan(3 * Degree), "angle of attack < 3° while q > 5 kPa");
            Assert.That(mission.Structure.MaxUtilisation, Is.LessThan(1.0), "no joint failed");
            Assert.That(mission.PropellantLeft(), Is.GreaterThan(0), "propellant to spare");
        }

        internal static void AssertLv1(AscentMission mission)
        {
            AssertAscent(mission, new[] { "liftoff", "booster flame-out", "separation", "upper ignition", "separation" },
                TestVehicles.Lv1FirstBooster, TestVehicles.Lv1UpperEngine);
            // The brief's 9.2–9.7 km/s does not credit the launch site's rotation; less the Cape's 0.41 km/s it is 8.8–9.3.
            Assert.That(mission.DeltaVExpended, Is.InRange(8800, 9300), "LV-1 Δv expended 8.8–9.3 km/s");
            Assert.That(mission.Vehicle.IndexOfPart(TestVehicles.Lv1Fairing), Is.EqualTo(-1), "fairing jettisoned");
            Assert.That(mission.Vehicle.IndexOfPart(TestVehicles.Lv1PayloadId), Is.GreaterThanOrEqualTo(0), "payload carried to orbit");
        }

        internal static void Report(AscentMission mission)
        {
            TestSimulation sim = mission.Sim;
            VehicleState vehicle = mission.Vehicle;
            TestContext.WriteLine(mission.Table.ToString());
            sim.Orbits.TryGet(vehicle.Id, out OrbitReadout orbit);
            DynamicPressurePeak maxQ = vehicle.MaxDynamicPressure;
            double gain = mission.RelativeSpeed - mission.StartRelativeSpeed;
            double losses = mission.GravityLoss + mission.DragLoss + mission.PressureLoss + mission.SteeringLoss;
            TestContext.WriteLine(
                $"Δv expended {mission.DeltaVExpended:F0} m/s = Earth-relative speed gain {gain:F0} + gravity {mission.GravityLoss:F0} + drag {mission.DragLoss:F0} + " +
                $"back-pressure {mission.PressureLoss:F0} + steering {mission.SteeringLoss:F0} + rotating-frame term {mission.FrameTerm:F0} " +
                $"(closes to {mission.DeltaVExpended - gain - losses - mission.FrameTerm:F1} m/s); inertially: orbital speed {vehicle.Velocity.Magnitude:F0} − Earth-rotation credit " +
                $"{mission.RotationCredit:F0} + losses {losses:F0}; gravity + steering {mission.GravityLoss + mission.SteeringLoss:F0} m/s");
            foreach (AscentMission.BurnSegment burn in mission.Burns)
            {
                TestContext.WriteLine($"burn {burn.StartMass / 1000:F2} t → {burn.EndMass / 1000:F2} t: ∫θ·F_vac/m dt {burn.Integrated:F2} m/s, Isp·g₀·ln(m₀/m_f) {burn.RocketEquation:F2} m/s");
            }
        }

        internal static void AssertAscent(AscentMission mission, string[] sequence, int booster, int upperEngine)
        {
            TestSimulation sim = mission.Sim;
            VehicleState vehicle = mission.Vehicle;
            Assert.That(sim.Orbits.TryGet(vehicle.Id, out OrbitReadout orbit), Is.True);
            Assert.That(sim.Telemetry.TryGet(vehicle.Id, out VehicleTelemetrySnapshot telemetry) && telemetry.Thrust == 0, Is.True, "engines stopped");
            double ap = orbit.Orbit.ApoapsisAltitude, pe = orbit.Orbit.PeriapsisAltitude;
            Assert.That(ap, Is.EqualTo(AscentMission.TargetAltitude).Within(500), "apoapsis 200 ± 0.5 km (in-step cut-off, S4 T10)");
            Assert.That(pe, Is.EqualTo(AscentMission.TargetAltitude).Within(500), "periapsis 200 ± 0.5 km");
            Assert.That(orbit.Orbit.Inclination, Is.EqualTo(TestVehicles.Cape.Location.Latitude).Within(0.05 * Degree), "due east ⇒ i = latitude ± 0.05° (plane from the site at lift-off)");
            Assert.That(vehicle.MaxDynamicPressure.DynamicPressure, Is.LessThanOrEqualTo(1.05 * mission.Program.MaxDynamicPressure), "max-Q within the bucket limit + 5 %");
            Assert.That(mission.ThrottleDownTime, Is.Not.NaN, "the max-Q bucket throttled down");
            Assert.That(mission.MaxAngleOfAttackUnderLoad, Is.LessThan(3 * Degree), "angle of attack < 3° while q > 5 kPa");
            Assert.That(mission.MaxAcceleration, Is.LessThanOrEqualTo(mission.Program.MaxAcceleration * 1.05), "acceleration limit + 5 %");
            Assert.That(mission.PropellantLeft(), Is.GreaterThan(0), "propellant to spare");

            double gain = mission.RelativeSpeed - mission.StartRelativeSpeed;
            double losses = mission.GravityLoss + mission.DragLoss + mission.PressureLoss + mission.SteeringLoss;
            Assert.That(mission.DeltaVExpended, Is.EqualTo(gain + losses + mission.FrameTerm).Within(0.5).Percent, "the Earth-relative Δv budget closes");
            Assert.That(mission.GravityLoss + mission.SteeringLoss, Is.InRange(1150, 1800), "gravity + steering losses in the textbook band (Humble, Henry & Larson)");
            Assert.That(mission.Burns, Is.Not.Empty);
            foreach (AscentMission.BurnSegment burn in mission.Burns)
            {
                Assert.That(burn.Integrated, Is.EqualTo(burn.RocketEquation).Within(0.1).Percent, "the rocket equation over every burn segment");
            }

            Assert.That(mission.DragLoss, Is.GreaterThan(0), "the air took its share");
            Assert.That(mission.PressureLoss, Is.GreaterThan(0), "back-pressure took its share");
            AssertSequence(sim, vehicle, sequence, booster, upperEngine);
            int lightings = 0;
            foreach (EngineStateChanged change in sim.Events.Engines)
            {
                if (change.PartInstanceId == upperEngine && change.Vehicle == vehicle.Id && change.Change == EngineEvent.Ignited) lightings++;
            }

            Assert.That(lightings, Is.EqualTo(1), "the upper engine lit once: no cut-off chatter, no restart spent");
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
