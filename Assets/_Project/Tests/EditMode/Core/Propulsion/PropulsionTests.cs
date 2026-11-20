using NUnit.Framework;
using Spatium.Core.Atmosphere;
using Spatium.Core.Flight;
using Spatium.Core.Math;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Core.Propulsion
{
    public sealed class PropulsionTests
    {
        const double G0 = 9.80665;

        static EngineModuleState EngineOf(VehicleState vehicle) => (EngineModuleState)vehicle.Parts[vehicle.IndexOfPart(TestParts.EngineS2)].Modules[0];

        static TankModuleState Tank(VehicleState vehicle, int module) => (TankModuleState)vehicle.Parts[vehicle.IndexOfPart(TestParts.TankS2)].Modules[module];

        [Test]
        public void Burning_a_stage_in_free_space_gives_the_rocket_equation_delta_v_and_burn_time()
        {
            TestSimulation sim = TestSimulation.FreeSpace();
            VehicleState vehicle = sim.SpawnFlying(TestParts.SingleStage());
            double m0 = TestParts.PodMass + TestParts.TankS2Dry + TestParts.TankS2Lox + TestParts.TankS2Rp1 + TestParts.EngineS2Dry;
            double propellant = TestParts.TankS2Lox + TestParts.TankS2Rp1;
            double m1 = m0 - propellant;
            double massFlow = TestParts.EngineS2Thrust / (TestParts.EngineS2IspVac * G0);
            double expectedDeltaV = TestParts.EngineS2IspVac * G0 * System.Math.Log(m0 / m1);
            double expectedBurnTime = propellant / massFlow;

            sim.Input(vehicle, 1, AttitudeMode.Free, Vector3d.Zero, 1);
            sim.StepUntil(() => sim.Events.Engines.Exists(e => e.Change == EngineEvent.FlamedOut), 10000);
            sim.Steps(5); // coasting afterwards must change nothing

            EngineStateChanged ignition = sim.Events.Engines.Find(e => e.Change == EngineEvent.Ignited);
            EngineStateChanged flameOut = sim.Events.Engines.Find(e => e.Change == EngineEvent.FlamedOut);
            double deltaV = vehicle.Velocity.Magnitude;
            TestContext.WriteLine($"dv rel err {(deltaV - expectedDeltaV) / expectedDeltaV}, burn {flameOut.Time - ignition.Time} vs {expectedBurnTime}");
            Assert.That(System.Math.Abs(deltaV - expectedDeltaV) / expectedDeltaV, Is.LessThan(1e-7), $"Δv {deltaV} vs Tsiolkovsky {expectedDeltaV}");
            Assert.That(sim.Mass.Get(vehicle).Mass, Is.EqualTo(m1).Within(1e-6), "every kilogram of propellant burned");
            // Burned to the last kilogram: the final step is pro rata, so burn time is exact to rounding.
            Assert.That(flameOut.Time - ignition.Time, Is.EqualTo(expectedBurnTime).Within(sim.Settings.FixedStep), "burn time = propellant / ṁ");
            Assert.That(Vector3d.Angle(vehicle.Velocity, Vector3d.UnitZ), Is.LessThan(1e-12), "thrust along the nose, no torque");
        }

        [Test]
        public void Telemetry_stage_delta_v_and_burn_time_follow_the_rocket_equation()
        {
            TestSimulation sim = TestSimulation.FreeSpace();
            VehicleState vehicle = sim.SpawnFlying(TestParts.SingleStage());
            sim.Input(vehicle, 1, AttitudeMode.Free, Vector3d.Zero, 1);
            sim.Steps(10);

            double propellant = Tank(vehicle, 0).Amount + Tank(vehicle, 1).Amount;
            double m = sim.Mass.Get(vehicle).Mass;
            double massFlow = TestParts.EngineS2Thrust / (TestParts.EngineS2IspVac * G0);
            Assert.That(sim.Telemetry.TryGet(vehicle.Id, out VehicleTelemetrySnapshot telemetry), Is.True);
            Assert.That(telemetry.StageDeltaV, Is.EqualTo(TestParts.EngineS2IspVac * G0 * System.Math.Log(m / (m - propellant))).Within(1e-9).Percent);
            Assert.That(telemetry.BurnTimeRemaining, Is.EqualTo(propellant / massFlow).Within(1e-9).Percent);
            Assert.That(telemetry.Acceleration, Is.EqualTo(TestParts.EngineS2Thrust / (m + 0.5 * massFlow * sim.Settings.FixedStep)).Within(1e-9).Percent);
        }

        [Test]
        public void An_engine_flames_out_when_its_first_propellant_runs_out()
        {
            TestSimulation sim = TestSimulation.FreeSpace();
            VehicleState vehicle = sim.SpawnFlying(TestParts.SingleStageLean());
            sim.Input(vehicle, 1, AttitudeMode.Free, Vector3d.Zero, 1);
            int steps = sim.StepUntil(() => sim.Events.Engines.Exists(e => e.Change == EngineEvent.FlamedOut), 10000);

            // LOX (80 % of the flow) runs out first; RP-1 left = capacity − LOX capacity × 0.2/0.8.
            double massFlow = TestParts.EngineS2Thrust / (TestParts.EngineS2IspVac * G0);
            double expectedTime = TestParts.TankS2Lox / (massFlow * TestParts.LeanLoxFraction);
            double expectedRp1Left = TestParts.TankS2Rp1 - TestParts.TankS2Lox * (1 - TestParts.LeanLoxFraction) / TestParts.LeanLoxFraction;
            Assert.That(steps * sim.Settings.FixedStep, Is.EqualTo(expectedTime).Within(sim.Settings.FixedStep));
            Assert.That(Tank(vehicle, 0).Amount, Is.EqualTo(0).Within(1e-9));
            Assert.That(Tank(vehicle, 1).Amount, Is.EqualTo(expectedRp1Left).Within(1e-6));

            EngineModuleState engine = EngineOf(vehicle);
            Assert.That(engine.Ignited, Is.False);
            Assert.That(engine.FlamedOut, Is.True);
            Vector3d velocity = vehicle.Velocity;
            sim.Steps(10);
            Assert.That(vehicle.Velocity, Is.EqualTo(velocity), "no thrust after flame-out");
            Assert.That(engine.CurrentThrust, Is.EqualTo(0));
        }

        /// <summary>
        /// One engine at throttle u with spool time T (full range) and thrust F on mass m, in vacuum, commanded to 0: the
        /// throttle ramps down over u·T at an average thrust F·u/2, so the tail-off delivers Δv = F·u²·T/(2m) — what
        /// <see cref="VehicleTelemetrySnapshot.ShutdownDeltaV"/> promised before the cut (the brief's F·u·T/(2m) is this at
        /// u = 1). The discrete ramp (throttle stepped before thrust each step) is short by half a step of thrust, so the
        /// tolerance is one step's Δv, F·u·dt/m. The engine does not relight during the tail-off.
        /// </summary>
        [Test]
        public void Shutdown_tail_off_delivers_the_promised_delta_v_without_a_relight()
        {
            const double u = 0.8;
            TestSimulation sim = TestSimulation.FreeSpace();
            VehicleState vehicle = sim.SpawnFlying(TestParts.SpoolingStage());
            sim.Input(vehicle, u, AttitudeMode.Free, Vector3d.Zero, 1);
            sim.Steps((int)(u * TestParts.SpoolTime / sim.Settings.FixedStep) + 5);
            EngineModuleState engine = EngineOf(vehicle);
            Assert.That(engine.Throttle, Is.EqualTo(u).Within(1e-12), "spooled up");

            sim.Telemetry.TryGet(vehicle.Id, out VehicleTelemetrySnapshot before);
            double mass = before.Mass;
            int ignitions = engine.Ignitions;
            int events = sim.Events.Engines.Count;
            Vector3d v0 = vehicle.Velocity;
            sim.Input(vehicle, 0, AttitudeMode.Free, Vector3d.Zero, 1);
            int steps = sim.StepUntil(() => engine.CurrentThrust == 0 && engine.Throttle == 0, 1000);

            double delivered = (vehicle.Velocity - v0).Magnitude;
            double expected = TestParts.EngineS2Thrust * u * u * TestParts.SpoolTime / (2 * mass);
            double oneStep = TestParts.EngineS2Thrust * u * sim.Settings.FixedStep / mass;
            TestContext.WriteLine($"tail-off {delivered:F4} m/s in {steps} steps; F·u²·T/(2m) {expected:F4}; telemetry {before.ShutdownDeltaV:F4}");
            Assert.That(before.ShutdownDeltaV, Is.EqualTo(expected).Within(1e-9).Percent, "telemetry promises the analytic tail-off");
            Assert.That(delivered, Is.EqualTo(expected).Within(oneStep));
            Assert.That(engine.Ignitions, Is.EqualTo(ignitions), "no restart spent");
            Assert.That(engine.Ignited, Is.False);
            for (int i = events; i < sim.Events.Engines.Count; i++)
            {
                Assert.That(sim.Events.Engines[i].Change, Is.Not.EqualTo(EngineEvent.Ignited), "no relight during the tail-off");
            }
        }

        [TestCase(101325.0)]
        [TestCase(50662.5)]
        public void Back_pressure_reduces_thrust_but_not_mass_flow(double pressure)
        {
            var sim = new TestSimulation(new PointMassGravity(0), new VacuumAtmosphere(), new ConstantAmbient(pressure), new NoTerrain());
            VehicleState vehicle = sim.SpawnFlying(TestParts.SingleStage());
            double m0 = sim.Mass.Get(vehicle).Mass;
            sim.Input(vehicle, 1, AttitudeMode.Free, Vector3d.Zero, 1);
            sim.Steps(1);

            double fVac = TestParts.EngineS2Thrust;
            double ratio = pressure / 101325.0;
            double expectedThrust = fVac - fVac * (1 - TestParts.EngineS2IspSl / TestParts.EngineS2IspVac) * ratio;
            double massFlow = fVac / (TestParts.EngineS2IspVac * G0);
            double dt = sim.Settings.FixedStep;
            Assert.That(EngineOf(vehicle).CurrentThrust, Is.EqualTo(expectedThrust).Within(1e-9).Percent);
            if (ratio == 1)
            {
                Assert.That(expectedThrust, Is.EqualTo(fVac * TestParts.EngineS2IspSl / TestParts.EngineS2IspVac).Within(1e-9).Percent,
                    "at sea level, thrust scales with Isp_sl / Isp_vac");
            }

            Assert.That(m0 - sim.Mass.Get(vehicle).Mass, Is.EqualTo(massFlow * dt).Within(1e-9).Percent, "mass flow is the vacuum rating");
            Assert.That(vehicle.Velocity.Magnitude, Is.EqualTo(expectedThrust / (m0 - 0.5 * massFlow * dt) * dt).Within(1e-9).Percent);
        }

        [Test]
        public void Back_pressure_loss_does_not_scale_with_throttle()
        {
            // F = θ·F_vac − p·A_e, A_e = F_vac(1 − Isp_sl/Isp_vac)/p_sl: at θ = 0.5 and sea level F = F_vac(Isp_sl/Isp_vac − 0.5).
            var sim = new TestSimulation(new PointMassGravity(0), new VacuumAtmosphere(), new ConstantAmbient(101325.0), new NoTerrain());
            VehicleState vehicle = sim.SpawnFlying(TestParts.SingleStage());
            sim.Input(vehicle, 0.5, AttitudeMode.Free, Vector3d.Zero, 1);
            sim.Steps(1);

            double expected = TestParts.EngineS2Thrust * (TestParts.EngineS2IspSl / TestParts.EngineS2IspVac - 0.5);
            Assert.That(EngineOf(vehicle).CurrentThrust, Is.EqualTo(expected).Within(1e-9).Percent);
        }

        [Test]
        public void Closing_the_throttle_shuts_the_engine_down_and_reopening_it_spends_a_restart()
        {
            // The upper engine allows 2 restarts. Staging lights it without spending one.
            TestSimulation sim = TestSimulation.FreeSpace();
            VehicleState vehicle = sim.SpawnFlying(TestParts.SingleStage());
            EngineModuleState engine = EngineOf(vehicle);
            sim.Input(vehicle, 1, AttitudeMode.Free, Vector3d.Zero, 1);
            sim.Steps(2);
            Assert.That(engine.Ignited, Is.True);
            Assert.That(engine.Ignitions, Is.EqualTo(1));

            for (int restart = 1; restart <= 2; restart++)
            {
                sim.Input(vehicle, 0, AttitudeMode.Free, Vector3d.Zero, 1);
                sim.Steps(2);
                Assert.That(engine.Ignited, Is.False, "throttle 0 is a shutdown");
                Assert.That(engine.CurrentThrust, Is.EqualTo(0));
                sim.Input(vehicle, 1, AttitudeMode.Free, Vector3d.Zero, 1);
                sim.Steps(2);
                Assert.That(engine.Ignited, Is.True, $"restart {restart}");
                Assert.That(engine.Ignitions, Is.EqualTo(1 + restart));
            }

            sim.Input(vehicle, 0, AttitudeMode.Free, Vector3d.Zero, 1);
            sim.Steps(2);
            sim.Input(vehicle, 1, AttitudeMode.Free, Vector3d.Zero, 1);
            sim.Steps(5);
            Assert.That(engine.Ignited, Is.False, "no restarts left: it stays off");
            Assert.That(engine.CurrentThrust, Is.EqualTo(0));
            Assert.That(sim.Events.Engines.FindAll(e => e.Change == EngineEvent.Shutdown).Count, Is.EqualTo(3));
            Assert.That(sim.Events.Engines.FindAll(e => e.Change == EngineEvent.Ignited).Count, Is.EqualTo(3));
            Assert.That(sim.Events.Engines.FindAll(e => e.Change == EngineEvent.RestartUnavailable).Count, Is.EqualTo(1), "one event per refusal");
        }

        [Test]
        public void An_engine_staged_with_the_throttle_closed_waits_and_lights_without_a_restart()
        {
            // The lower engine allows no restarts at all: its staged ignition must still work, throttle closed or not.
            TestSimulation sim = TestSimulation.FreeSpace();
            VehicleState vehicle = sim.SpawnFlying(TestParts.TwoStage());
            var engine = (EngineModuleState)vehicle.Parts[vehicle.IndexOfPart(TestParts.EngineS1)].Modules[0];
            sim.Input(vehicle, 0, AttitudeMode.Free, Vector3d.Zero, 1);
            sim.Steps(3);
            Assert.That(engine.Ignited, Is.True, "lit at zero throttle, not shut down");
            Assert.That(engine.CurrentThrust, Is.EqualTo(0));

            sim.Input(vehicle, 1, AttitudeMode.Free, Vector3d.Zero, 1);
            sim.Steps(1);
            Assert.That(engine.CurrentThrust, Is.GreaterThan(0));
            Assert.That(engine.Ignitions, Is.EqualTo(1));
            Assert.That(sim.Events.Engines.FindAll(e => e.Change == EngineEvent.Shutdown), Is.Empty);
        }
    }
}
