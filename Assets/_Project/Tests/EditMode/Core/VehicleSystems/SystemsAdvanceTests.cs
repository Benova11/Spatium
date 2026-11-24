using System.Collections.Generic;
using NUnit.Framework;
using Spatium.Core.Flight;
using Spatium.Core.LifeSupport;
using Spatium.Core.Math;
using Spatium.Core.Mission;
using Spatium.Core.Orbits;
using Spatium.Core.Power;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;
using Spatium.Core.VehicleSystems;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Core.VehicleSystems
{
    /// <summary>
    /// The systems advance in the default suite (S6 gate-4 S2, S5, S6): step-versus-jump parity of the whole return stack over one LEO orbit
    /// (the LongRun's ten-orbit parity in short), an advance that needs more segments than the forecast cap still reaching its end, and the
    /// mission's systems summary read again when the crew is lost inside a rails jump.
    /// </summary>
    public sealed class SystemsAdvanceTests
    {
        const double Plenty = 1e6;

        /// <summary>
        /// The M6 return stack (batteries, wings deploying, the crew's stores, an RCS hold) on a 300 km LEO for one orbit: one
        /// <see cref="IVehicleSystems.Advance"/> across the orbit, and 1 s steps along the same conic, across both shadow boundaries. Every
        /// battery's energy and store's amount changes the same to 1e-6 of its change (summation order: brief §9 numerics); the RCS tanks' to
        /// 1e-5 — the hold's closed-form rate is held at a segment's starting inertia, which the steps re-read as the stack drains (measured
        /// 2.4e-6; the board's "inertia across long holds", review Q2).
        /// </summary>
        [Test]
        public void One_orbit_in_one_jump_equals_one_orbit_of_small_steps()
        {
            TestSimulation jump = ReturnStack(out VehicleState a, out double period);
            TestSimulation steps = ReturnStack(out VehicleState b, out _);
            double t0 = jump.Universe.Time;
            List<double> start = Amounts(a, out List<bool> tanks);

            jump.Systems.Advance(a, t0, period);

            const double dt = 1.0;
            int n = (int)System.Math.Ceiling(period / dt);
            StateVector initial = b.State;
            for (int i = 0; i < n; i++)
            {
                double t = t0 + i * dt, step = System.Math.Min(dt, t0 + period - t);
                StateVector now = steps.Gravity.Coast(TestBodies.Earth, initial, t0, t - t0);
                b.Position = now.Position;
                b.Velocity = now.Velocity;
                steps.Systems.Advance(b, t, step);
            }

            Assert.That(jump.Events.Systems.FindAll(e => e.Kind == VehicleSystemEventKind.EclipseEntered).Count, Is.EqualTo(1), "one shadow entry");
            Assert.That(jump.Events.Systems.FindAll(e => e.Kind == VehicleSystemEventKind.EclipseExited).Count, Is.EqualTo(1), "one shadow exit");
            List<double> afterJump = Amounts(a, out _), afterSteps = Amounts(b, out _);
            int changed = 0;
            for (int i = 0; i < start.Count; i++)
            {
                double deltaJump = afterJump[i] - start[i], deltaSteps = afterSteps[i] - start[i];
                changed += deltaJump != 0 ? 1 : 0;
                double relative = tanks[i] ? 1e-5 : 1e-6;
                Assert.That(deltaSteps, Is.EqualTo(deltaJump).Within(relative * System.Math.Abs(deltaJump) + 1e-9), $"amount {i}: steps against the jump");
            }

            Assert.That(changed, Is.GreaterThanOrEqualTo(6), "batteries, the crew's stores and the RCS all moved");
        }

        /// <summary>
        /// S5: an advance never stops short of its end. Three LEO orbits of a wing and a battery (six shadow boundaries, so more than four
        /// segments) advanced by systems whose forecast cap is four segments: three eclipses are met and the bank ends bit-identical to the
        /// same advance under the default cap.
        /// </summary>
        [Test]
        public void An_advance_needing_more_segments_than_the_cap_reaches_its_end()
        {
            var capped = new SystemsForecastSettings(SystemsForecastSettings.Default.Leads, SystemsForecastSettings.Default.SamplesPerRevolution,
                SystemsForecastSettings.Default.Tolerance, SystemsForecastSettings.Default.MaxSampleStep, 4, SystemsForecastSettings.Default.ReadoutHorizon);
            SystemsRig small = PowerRig(out VehicleState a, out double period);
            SystemsRig full = PowerRig(out VehicleState b, out _);
            var systems = new Spatium.Core.VehicleSystems.VehicleSystems(
                new VehicleSystemRules(new PowerRule(small.Sim.PowerModel, small.Sim.Sunlight, PowerSettings.Default, capped)),
                new VehiclePaths(small.Sim.Gravity, small.Sim.Frames, small.Sim.Hold), small.Sim.SystemLog, capped);
            double t0 = small.Sim.Universe.Time;

            systems.Advance(a, t0, 3 * period);
            full.Sim.Systems.Advance(b, t0, 3 * period);

            Assert.That(small.Sim.Events.Systems.FindAll(e => e.Kind == VehicleSystemEventKind.EclipseEntered).Count, Is.EqualTo(3), "every eclipse met");
            Assert.That(small.Energy(a), Is.EqualTo(full.Energy(b)), "the bank where the uncapped advance leaves it");
        }

        /// <summary>
        /// S6: a crew lost inside a rails jump (no LiOH: CO₂ reaches 8 kPa at 4.72 h of a 6 h jump) ends the mission at the loss; the systems
        /// recorder's step over that jump still reads the state the jump left — the cabin's 8 kPa peak and the water left — not the figures of
        /// before the jump.
        /// </summary>
        [Test]
        public void A_crew_lost_inside_a_rails_jump_leaves_the_summary_read_at_the_jump_end()
        {
            var rig = new SystemsRig(
                new CommandModuleDefinition(Vector3d.Zero, 2, 20),
                TestSystems.Cabin(),
                new ConsumableStoreModuleDefinition(LifeSupportResources.Oxygen, Plenty, SupplyOrder.Primary),
                new ConsumableStoreModuleDefinition(LifeSupportResources.Water, Plenty, SupplyOrder.Primary),
                new ConsumableStoreModuleDefinition(LifeSupportResources.Food, Plenty, SupplyOrder.Primary));
            VehicleState v = rig.Orbit(TestBodies.EarthRadius + 400e3, Vector3d.UnitX, Vector3d.UnitY, QuaternionD.Identity);
            UniverseState universe = rig.Sim.Universe;
            universe.Mission.Vehicle = v.Id;
            var recorder = new MissionSystemsRecorderPhase(rig.Sim.PowerModel, rig.Sim.LifeSupport, rig.Sim.Supply, rig.Parts);
            double t0 = universe.Time, span = 6 * 3600.0;

            rig.Sim.Systems.Advance(v, t0, span);
            universe.AdvanceBy(span);
            recorder.Step(universe, new StepContext(t0, span, universe.StepCount - 1));

            MissionSystemsRecord summary = universe.Mission.Systems;
            Assert.That(universe.Mission.EndTime, Is.GreaterThan(t0).And.LessThan(t0 + span), "the mission ended inside the jump");
            Assert.That(summary.PeakCarbonDioxide, Is.EqualTo(8000).Within(1e-6), "the peak at the loss");
            Assert.That(summary.Water, Is.EqualTo(rig.Sim.LifeSupport.Total(v, LifeSupportResources.Water)), "the water the jump left");
            Assert.That(summary.Water, Is.LessThan(Plenty), "drawn over the jump");
        }

        static TestSimulation ReturnStack(out VehicleState stack, out double period)
        {
            PartCatalog parts = TestLv9.Catalog();
            TestSimulation sim = TestSimulation.EarthWithoutAir(parts);
            sim.Universe.Restore(TestBodies.GameEpoch, 0, sim.Settings.FixedStep);
            double r = TestBodies.EarthRadius + 300e3;
            stack = sim.Spawn(TestLv9.ReturnStack(parts), new Vector3d(r, 0, 0), new Vector3d(0, System.Math.Sqrt(TestBodies.EarthMu / r), 0), QuaternionD.Identity,
                Situation.Coasting);
            sim.Universe.ActiveVehicleId = stack.Id;
            stack.Commands.AttitudeMode = AttitudeMode.StabilityAssist;
            sim.Inputs.Write(stack.Id, new ControlInput(0, 0, 0, 0, AttitudeMode.StabilityAssist, Vector3d.Zero, 0).WithAppendages(DeployCommand.Deploy, DeployCommand.Deploy));
            period = 2 * System.Math.PI * System.Math.Sqrt(r * r * r / TestBodies.EarthMu);
            return sim;
        }

        static SystemsRig PowerRig(out VehicleState vehicle, out double period)
        {
            var probe = new SystemsRig();
            double t0 = TestBodies.GameEpoch, r = TestBodies.EarthRadius + 200e3;
            Vector3d s = probe.SunFromEarth(t0);
            double flux = PowerSettings.Default.FluxAt(probe.Sim.Ephemeris.StateRelativeTo(TestBodies.Sun, TestBodies.Earth, t0).Position.Magnitude);
            var rig = new SystemsRig(new SolarPanelModuleDefinition(3330 / (flux * 0.255), 0.255, Vector3d.UnitX, 0, 0), new BatteryModuleDefinition(1e9, 1e9),
                TestSystems.Loads(new LoadEntry(1600, LoadCondition.Always, LoadPhase.Any)));
            Vector3d u = Vector3d.Cross(s, Vector3d.UnitZ).Normalized, normal = Vector3d.Cross(s, u);
            vehicle = rig.Orbit(r, s, u, QuaternionD.FromTo(Vector3d.UnitX, normal));
            rig.Sim.PowerModel.Store(vehicle, 0.5e9);
            period = 2 * System.Math.PI * System.Math.Sqrt(r * r * r / TestBodies.EarthMu);
            return rig;
        }

        /// <summary>Every battery's energy, store's amount and tank's propellant, in part and module order.</summary>
        static List<double> Amounts(VehicleState vehicle, out List<bool> tanks)
        {
            var amounts = new List<double>();
            tanks = new List<bool>();
            foreach (PartState part in vehicle.Parts)
            {
                foreach (IPartModuleState module in part.Modules)
                {
                    switch (module)
                    {
                        case BatteryModuleState battery:
                            amounts.Add(battery.Energy);
                            tanks.Add(false);
                            break;
                        case StoreModuleState store:
                            amounts.Add(store.Amount);
                            tanks.Add(false);
                            break;
                        case TankModuleState tank:
                            amounts.Add(tank.Amount);
                            tanks.Add(true);
                            break;
                    }
                }
            }

            return amounts;
        }
    }
}
