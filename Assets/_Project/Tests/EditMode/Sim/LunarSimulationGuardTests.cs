using NUnit.Framework;
using Spatium.Core.Bodies;
using Spatium.Core.Flight;
using Spatium.Core.Math;
using Spatium.Core.Orbits;
using Spatium.Core.Planning;
using Spatium.Core.Prediction;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;
using Spatium.Tests.EditMode.Core;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Sim
{
    /// <summary>
    /// The simulation guards for the Moon mission's mechanics (gauntlet gate 5, with <see cref="SimulationGuardTests"/>; Sprint 4 T8),
    /// cheap enough for the default run: conservation on an epoch-anchored coast through the SOI change, rails ↔ physics hand-off
    /// parity in lunar orbit, determinism of the end-to-end mission's first legs, and warp parity of a node burn flown by EXEC.
    /// </summary>
    public sealed class LunarSimulationGuardTests
    {
        const double Frame = 1.0 / 60.0;

        /// <summary>
        /// A translunar coast passing ~1,000 km over the Moon: on rails at ×1 000 to two minutes before the SOI change, then fixed
        /// steps at ×1 (the epoch-anchored coast) through it, then rails again for six hours. On each patch the specific energy and
        /// angular momentum about its body stay what they were (1e-10 relative), and the change happens once, at the predicted instant.
        /// </summary>
        [Test]
        public void SOI_an_epoch_anchored_coast_through_the_change_conserves_energy_and_angular_momentum_on_each_patch()
        {
            TestSimulation sim = TestSimulation.Earth();
            const double arrival = 5 * TestBodies.Day, beyond = 6000e3;
            StateVector moon = sim.Ephemeris.StateRelativeToParent(TestBodies.Moon, arrival);
            double rp = TestBodies.EarthRadius + 300e3, ra = moon.Position.Magnitude + beyond, a = 0.5 * (rp + ra), mu = TestBodies.EarthMu;
            double departure = arrival - System.Math.PI * System.Math.Sqrt(a * a * a / mu);
            Vector3d periapsis = -moon.Position.Normalized;
            Vector3d along = Vector3d.Cross(Vector3d.Cross(moon.Position, moon.Velocity).Normalized, periapsis);
            sim.Universe.Restore(departure, 0, sim.Settings.FixedStep);
            VehicleState pod = sim.Spawn(TestParts.PodOnly(), periapsis * rp, along * System.Math.Sqrt(mu * (2 / rp - 1 / a)), QuaternionD.Identity, Situation.Flying);
            sim.Universe.ActiveVehicleId = pod.Id;
            var prediction = new TrajectoryPrediction();
            sim.Predictor.Predict(new PredictionRequest(TestBodies.Earth, pod.State, departure, 3, 10 * TestBodies.Day, TestBodies.Moon, PredictionPrecision.Fine),
                System.Array.Empty<ManoeuvreNode>(), prediction);
            double crossing = prediction.Patches[0].EndTime;

            var earth = new Invariants(TestBodies.EarthMu);
            var lunar = new Invariants(TestBodies.MoonMu);
            // Arrive on rails a little before the crossing, off the step grid (as the SOI guard does), so the change falls inside a fixed step.
            const double lead = 120.0137;
            void Record() => (pod.ReferenceBody == TestBodies.Earth ? earth : lunar).Record(pod.State);
            sim.Clock.RequestWarpRate(1000);
            while (sim.Universe.Time < crossing - lead)
            {
                sim.Coordinator.Advance(System.Math.Min(Frame, (crossing - lead - sim.Universe.Time) / 1000));
                Record();
            }

            sim.Clock.RequestWarpRate(1);
            for (int i = 0; i < (int)(720 / sim.Settings.FixedStep); i++)
            {
                sim.Steps(1);
                Record();
            }

            sim.Clock.RequestWarpRate(1000);
            double end = sim.Universe.Time + 6 * 3600.0;
            while (sim.Universe.Time < end)
            {
                sim.Coordinator.Advance(Frame);
                Record();
            }

            double periselene = PeriapsisRadius(pod.State, TestBodies.MoonMu) - TestBodies.MoonRadius;
            TestContext.WriteLine($"SOI change at {crossing - departure:F1} s after departure (event {sim.Events.ReferenceChanges[0].Time - crossing:E2} s from the prediction); " +
                                  $"Earth patch |Δε| {earth.Energy:E2}, |Δh| {earth.Momentum:E2} over {earth.Samples} samples; Moon patch |Δε| {lunar.Energy:E2}, " +
                                  $"|Δh| {lunar.Momentum:E2} over {lunar.Samples}; periselene {periselene / 1000:F0} km");
            Assert.That(sim.Events.ReferenceChanges.Count, Is.EqualTo(1));
            Assert.That(System.Math.Abs(sim.Events.ReferenceChanges[0].Time - crossing), Is.LessThanOrEqualTo(sim.Settings.FixedStep), "the change at the predicted instant, to one step");
            Assert.That(pod.ReferenceBody, Is.EqualTo(TestBodies.Moon));
            Assert.That(pod.Situation, Is.EqualTo(Situation.Coasting), "on rails throughout");
            Assert.That(periselene, Is.GreaterThan(500e3), "a flyby, not an impact");
            Assert.That(earth.Samples, Is.GreaterThan(100));
            Assert.That(lunar.Samples, Is.GreaterThan(1000));
            Assert.That(earth.Energy, Is.LessThan(1e-10));
            Assert.That(earth.Momentum, Is.LessThan(1e-10));
            Assert.That(lunar.Energy, Is.LessThan(1e-10));
            Assert.That(lunar.Momentum, Is.LessThan(1e-10));
        }

        /// <summary>
        /// A pod in a 100 km lunar orbit: the hand-off both ways leaves the state untouched, and the path through 50 rails steps, 50
        /// integrated and 50 rails matches Kepler about the Moon (1e-9 relative) — the Earth guard's parity, near the Moon.
        /// </summary>
        [Test]
        public void Handoff_parity_in_lunar_orbit_the_regime_change_never_touches_the_state_and_the_path_matches_Kepler()
        {
            TestSimulation sim = TestSimulation.Earth();
            double r = TestBodies.MoonRadius + 100e3, speed = System.Math.Sqrt(TestBodies.MoonMu / r);
            var start = new StateVector(new Vector3d(r, 0, 0), new Vector3d(0, -speed * System.Math.Cos(0.1), speed * System.Math.Sin(0.1)));
            VehicleState pod = sim.Factory.Create(TestParts.PodOnly(), new VehiclePlacement(TestBodies.Moon, start, QuaternionD.Identity, Vector3d.Zero, Situation.Flying));
            double t0 = sim.Universe.Time;

            sim.Steps(50);
            Assert.That(pod.Situation, Is.EqualTo(Situation.Coasting), "100 km over the Moon: on rails");
            StateVector before = pod.State;
            sim.KeepOffRails(pod);
            sim.Handoff.Update(sim.Universe, sim.Universe.Time);
            Assert.That(pod.Situation, Is.EqualTo(Situation.Flying));
            Assert.That(pod.State, Is.EqualTo(before), "on → off: state unchanged");
            sim.Inputs.Write(pod.Id, default);
            sim.Handoff.Update(sim.Universe, sim.Universe.Time);
            Assert.That(pod.Situation, Is.EqualTo(Situation.Coasting));
            Assert.That(pod.State, Is.EqualTo(before), "off → on: state unchanged");

            sim.KeepOffRails(pod);
            sim.Steps(50);
            Assert.That(pod.Situation, Is.EqualTo(Situation.Flying));
            sim.Inputs.Write(pod.Id, default);
            sim.Steps(50);
            Assert.That(pod.Situation, Is.EqualTo(Situation.Coasting));

            StateVector kepler = sim.OrbitMath.Propagate(start, TestBodies.MoonMu, sim.Universe.Time - t0);
            double position = Vector3d.Distance(pod.Position, kepler.Position) / kepler.Position.Magnitude;
            double velocity = Vector3d.Distance(pod.Velocity, kepler.Velocity) / kepler.Velocity.Magnitude;
            TestContext.WriteLine($"lunar orbit, 150 steps through two hand-offs: position {position:E2}, velocity {velocity:E2} relative to Kepler");
            Assert.That(pod.ReferenceBody, Is.EqualTo(TestBodies.Moon));
            Assert.That(position, Is.LessThan(1e-9));
            Assert.That(velocity, Is.LessThan(1e-9));
        }

        /// <summary>
        /// The end-to-end mission's first legs twice (the full run is the LongRun's): the stock LV-9 warped on the pad from the game's
        /// start, lift-off and 30 s of the ascent program in 60 Hz frames at ×4 — bit-identical.
        /// </summary>
        [Test]
        public void Determinism_the_lunar_missions_pad_warp_and_lift_off_twice_are_bit_identical()
        {
            var first = new LunarMission(false);
            var second = new LunarMission(false);
            double liftOff = LunarMission.GameStart + 3 * 3600.0 + 0.37;
            first.FlyFirstSeconds(liftOff, 30.0);
            second.FlyFirstSeconds(liftOff, 30.0);
            double altitude = first.Vehicle.Position.Magnitude - TestBodies.EarthRadius;
            TestContext.WriteLine($"30 s after the engage: {altitude:F0} m, {first.Sim.Universe.StepCount} steps");
            Assert.That(first.Vehicle.Situation, Is.EqualTo(Situation.Flying), "lifted off");
            Assert.That(altitude, Is.GreaterThan(500.0));
            Assert.That(second.Sim.Universe.StepCount, Is.EqualTo(first.Sim.Universe.StepCount));
            Assert.That(StateHash.Of(second.Sim.Universe), Is.EqualTo(StateHash.Of(first.Sim.Universe)));
        }

        /// <summary>
        /// A 100 m/s prograde node in LEO flown by EXEC twice: at ×1 one step a frame, and as a player flies it — rails warp ×1 000
        /// asked for every frame while EXEC waits (the stop at the ignition must still let it light), physics ×4 through the burn. The
        /// ignition, the residual (≤ 0.02 m/s) and the orbit after agree.
        /// </summary>
        [Test]
        public void Warp_parity_a_node_burn_by_EXEC_at_1x_and_at_rails_then_4x_lights_on_time_and_lands_on_the_same_orbit()
        {
            (FlightProgramState slow, StateVector slowState, double slowIgnition) = BurnNode(false);
            (FlightProgramState fast, StateVector fastState, double fastIgnition) = BurnNode(true);
            double mu = TestBodies.EarthMu;
            double apoapsis = ApoapsisRadius(fastState, mu) - ApoapsisRadius(slowState, mu), periapsis = PeriapsisRadius(fastState, mu) - PeriapsisRadius(slowState, mu);
            TestContext.WriteLine($"×1: {slow.Outcome}, residual {slow.Report.Value2 * 1000:F2} mm/s; rails/×4: {fast.Outcome}, residual {fast.Report.Value2 * 1000:F2} mm/s; " +
                                  $"ignition {fastIgnition - slowIgnition:+0.000;−0.000} s; apoapsis {apoapsis:F3} m, periapsis {periapsis:F3} m apart");
            Assert.That(slow.Outcome, Is.EqualTo(ProgramOutcome.Completed));
            Assert.That(fast.Outcome, Is.EqualTo(ProgramOutcome.Completed), "lit and completed under warp");
            Assert.That(fastIgnition - slowIgnition, Is.EqualTo(0).Within(0.02 + 1e-9), "same ignition to one step");
            Assert.That(slow.Report.Value2, Is.LessThanOrEqualTo(0.02));
            Assert.That(fast.Report.Value2, Is.LessThanOrEqualTo(0.02));
            Assert.That(System.Math.Abs(apoapsis), Is.LessThan(1.0), "apoapsis within 1 m");
            Assert.That(System.Math.Abs(periapsis), Is.LessThan(1.0), "periapsis within 1 m");
        }

        static (FlightProgramState program, StateVector state, double ignition) BurnNode(bool warped)
        {
            TestSimulation sim = TestSimulation.EarthWithoutAir();
            double r = TestBodies.EarthRadius + 200e3;
            VehicleState vehicle = sim.Spawn(TestParts.SingleStage(), new Vector3d(r, 0, 0), new Vector3d(0, System.Math.Sqrt(TestBodies.EarthMu / r), 0),
                QuaternionD.Identity, Situation.Flying);
            sim.Universe.ActiveVehicleId = vehicle.Id;
            sim.Input(vehicle, 0, AttitudeMode.StabilityAssist, Vector3d.UnitZ, 1);
            sim.Steps(1);
            int node = sim.PlanEditor.Add(vehicle.Id, sim.Universe.Time + 1800.0).NodeId;
            sim.PlanEditor.SetComponents(vehicle.Id, node, 100.0, 0, 0);
            sim.Inputs.TryRead(vehicle.Id, out ControlInput pilot);
            sim.Inputs.Write(vehicle.Id, pilot.WithProgram(FlightProgramId.Execute));
            double ignition = double.NaN, end = sim.Universe.Time + 2400.0;
            while (vehicle.Program.Outcome == ProgramOutcome.None && sim.Universe.Time < end)
            {
                if (warped)
                {
                    sim.Clock.RequestWarpRate(vehicle.Program.Execution.Phase == ProgramPhase.ExecWait ? 1000.0 : 4.0);
                    sim.Coordinator.Advance(Frame);
                }
                else
                {
                    sim.Steps(1);
                }

                if (double.IsNaN(ignition) && BurnRemaining.IsIgnited(vehicle.Program.Execution))
                {
                    ignition = vehicle.Program.Execution.ThrottleOpenedAt;
                }
            }

            // Both runs compared at one instant, on rails after the burn.
            double at = sim.Universe.Time + 600.0;
            return (vehicle.Program, sim.OrbitMath.Propagate(vehicle.State, TestBodies.EarthMu, at - sim.Universe.Time), ignition);
        }

        static double PeriapsisRadius(StateVector state, double mu) => Apsis(state, mu, -1);

        static double ApoapsisRadius(StateVector state, double mu) => Apsis(state, mu, 1);

        static double Apsis(StateVector state, double mu, int sign)
        {
            double r = state.Position.Magnitude;
            double a = 1.0 / (2.0 / r - state.Velocity.SqrMagnitude / mu);
            double h = Vector3d.Cross(state.Position, state.Velocity).Magnitude;
            return a * (1 + sign * System.Math.Sqrt(System.Math.Max(0, 1 - h * h / (mu * a))));
        }

        /// <summary>The largest relative change of the specific energy and angular momentum about one body over the states recorded.</summary>
        sealed class Invariants
        {
            readonly double _mu;
            double _energy = double.NaN;
            Vector3d _momentum;

            public Invariants(double mu) => _mu = mu;

            public double Energy { get; private set; }
            public double Momentum { get; private set; }
            public int Samples { get; private set; }

            public void Record(StateVector state)
            {
                double energy = 0.5 * state.Velocity.SqrMagnitude - _mu / state.Position.Magnitude;
                Vector3d momentum = Vector3d.Cross(state.Position, state.Velocity);
                if (double.IsNaN(_energy))
                {
                    _energy = energy;
                    _momentum = momentum;
                }

                Energy = System.Math.Max(Energy, System.Math.Abs((energy - _energy) / _energy));
                Momentum = System.Math.Max(Momentum, (momentum - _momentum).Magnitude / _momentum.Magnitude);
                Samples++;
            }
        }
    }
}
