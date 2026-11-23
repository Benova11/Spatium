using NUnit.Framework;
using Spatium.Core.Math;
using Spatium.Core.Orbits;
using Spatium.Core.Power;
using Spatium.Core.Vehicles;
using Spatium.Core.VehicleSystems;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Core.VehicleSystems
{
    /// <summary>
    /// Brief §9 (area 1, Finding 1): ten LEO orbits (200 km, β 0) of a vehicle making 3,330 W in the Sun and drawing 1,600 W, advanced in
    /// one 10⁶×-sized call and in 0.02 s steps (the vehicle coasting along the conic between them, as the fixed-step phase sees it) — the same
    /// <see cref="IVehicleSystems.Advance"/>. Parity to 1e-6 relative (summation order, not bit-exact: brief numerics); each orbit's energy in
    /// eclipse and in the Sun against the brief's −1.046 and +1.402 kWh (unclamped: a bank too large to fill or empty).
    /// </summary>
    [Category("LongRun")]
    public sealed class WarpParityTests
    {
        const double Generation = 3330, Load = 1600, Capacity = 1e9;

        [SetUp]
        public void OnlyWhenRequested() => Spatium.Tests.EditMode.Sim.LongRunGate.RequireRequest();

        [Test]
        public void Ten_orbits_in_one_jump_equal_ten_orbits_of_fixed_steps()
        {
            SystemsRig jump = Rig(out VehicleState a, out double period);
            SystemsRig steps = Rig(out VehicleState b, out _);
            double t0 = jump.Sim.Universe.Time, span = 10 * period, e0 = jump.Energy(a);

            jump.Sim.Systems.Advance(a, t0, span);

            const double dt = 0.02;
            long n = (long)System.Math.Round(span / dt);
            // The vehicle at each step's start on the one conic from t₀ (chaining 2.6 million propagations would drift metres — ms of shadow timing).
            StateVector initial = b.State;
            for (long i = 0; i < n; i++)
            {
                double t = t0 + i * dt, step = i == n - 1 ? t0 + span - t : dt;
                StateVector now = steps.Sim.Gravity.Coast(TestBodies.Earth, initial, t0, t - t0);
                b.Position = now.Position;
                b.Velocity = now.Velocity;
                steps.Sim.Systems.Advance(b, t, step);
            }

            double deltaJump = jump.Energy(a) - e0, deltaSteps = steps.Energy(b) - e0;
            int eclipsesJump = jump.Sim.Events.Systems.FindAll(e => e.Kind == VehicleSystemEventKind.EclipseEntered).Count;
            TestContext.WriteLine($"10 orbits: jump {deltaJump / 3.6e6:F6} kWh, {n} steps {deltaSteps / 3.6e6:F6} kWh, relative {(deltaSteps - deltaJump) / deltaJump:E2}; {eclipsesJump} eclipses");
            Assert.That(deltaSteps, Is.EqualTo(deltaJump).Within(1e-6 * System.Math.Abs(deltaJump)), "parity, 1e-6 relative");

            // Per orbit, from the eclipses the jump found: −P_L·t_e/η_d in shadow, +η_c·(P_g − P_L)·t_s in the Sun (brief: −1.046, +1.402 kWh).
            var entered = jump.Sim.Events.Systems.FindAll(e => e.Kind == VehicleSystemEventKind.EclipseEntered);
            var exited = jump.Sim.Events.Systems.FindAll(e => e.Kind == VehicleSystemEventKind.EclipseExited);
            double eclipse = exited[1].Time - entered[1].Time, sunlit = period - eclipse;
            Assert.That(Load * eclipse / 0.95 / 3.6e6, Is.EqualTo(1.046).Within(0.001), "brief: −1.046 kWh per eclipse");
            Assert.That(0.95 * (Generation - Load) * sunlit / 3.6e6, Is.EqualTo(1.402).Within(0.002), "brief: +1.402 kWh per sunlit arc");
        }

        static SystemsRig Rig(out VehicleState vehicle, out double period)
        {
            var probe = new SystemsRig();
            double t0 = TestBodies.GameEpoch, r = TestBodies.EarthRadius + 200e3;
            Vector3d s = probe.SunFromEarth(t0);
            double flux = PowerSettings.Default.FluxAt(probe.Sim.Ephemeris.StateRelativeTo(TestBodies.Sun, TestBodies.Earth, t0).Position.Magnitude);
            // A wing sized to give 3,330 W at the flux here, its boom (part +X) along the orbit normal: always square to the Sun (β 0).
            var rig = new SystemsRig(new SolarPanelModuleDefinition(Generation / (flux * 0.255), 0.255, Vector3d.UnitX, 0, 0),
                new BatteryModuleDefinition(Capacity, 1e9), TestSystems.Loads(new LoadEntry(Load, LoadCondition.Always, LoadPhase.Any)));
            Vector3d u = Vector3d.Cross(s, Vector3d.UnitZ).Normalized, normal = Vector3d.Cross(s, u);
            vehicle = rig.Orbit(r, s, u, QuaternionD.FromTo(Vector3d.UnitX, normal));
            rig.Sim.PowerModel.Store(vehicle, 0.5 * Capacity);
            period = 2 * System.Math.PI * System.Math.Sqrt(r * r * r / TestBodies.EarthMu);
            return rig;
        }
    }
}
