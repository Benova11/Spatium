using System.Diagnostics;
using NUnit.Framework;
using Spatium.Core.Math;
using Spatium.Core.Orbits;
using Spatium.Core.Vehicles;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Core.Simulation
{
    /// <summary>
    /// Coasting at ×1 is epoch-anchored (S4 T4; the planning task's finding: re-deriving the conic from each 0.02 s step's result
    /// drifted ≈ 1e-13 a Kepler solve, ≈ 140 m a day in low lunar orbit). A pod in a 100 × 120 km lunar orbit coasts one day in
    /// fixed steps at ×1 (4.3 million steps: category LongRun, ≈ 12 s): it ends on the analytic Kepler state to 1e-9 relative, and on the same state as a day of ×1,000 rails warp.
    /// </summary>
    [Category("LongRun")]
    public sealed class CoastDriftTests
    {
        [SetUp]
        public void OnlyWhenRequested() => Spatium.Tests.EditMode.Sim.LongRunGate.RequireRequest();

        const double Day = 86400.0;

        static VehicleState InLunarOrbit(TestSimulation sim)
        {
            double mu = TestBodies.MoonMu, rp = TestBodies.MoonRadius + 100e3, ra = TestBodies.MoonRadius + 120e3;
            double vp = System.Math.Sqrt(mu * 2 * ra / (rp * (rp + ra)));
            VehicleState pod = sim.Factory.Create(TestParts.PodOnly(), new VehiclePlacement(TestBodies.Moon,
                new StateVector(new Vector3d(rp, 0, 0), new Vector3d(0, vp * 0.6, vp * 0.8)), QuaternionD.Identity, Vector3d.Zero, Situation.Coasting));
            sim.Universe.ActiveVehicleId = pod.Id;
            return pod;
        }

        [Test]
        public void A_day_coasting_at_x1_is_the_analytic_conic_and_the_x1000_result()
        {
            TestSimulation once = TestSimulation.OverTerrain(TestSimulation.FlatGround(), TestParts.Catalog());
            VehicleState pod = InLunarOrbit(once);
            StateVector start = pod.State;
            double t0 = once.Universe.Time;
            var watch = Stopwatch.StartNew();
            int steps = (int)System.Math.Round(Day / once.Settings.FixedStep);
            once.Steps(steps);
            StateVector analytic = once.OrbitMath.Propagate(start, TestBodies.MoonMu, once.Universe.Time - t0);
            double error = (pod.Position - analytic.Position).Magnitude;

            TestSimulation warped = TestSimulation.OverTerrain(TestSimulation.FlatGround(), TestParts.Catalog());
            VehicleState other = InLunarOrbit(warped);
            warped.Clock.RequestWarpRate(1000);
            while (warped.Universe.Time < once.Universe.Time - 1e-9)
            {
                warped.Coordinator.Advance(System.Math.Min(0.05, (once.Universe.Time - warped.Universe.Time) / 1000.0));
            }

            StateVector atSame = warped.OrbitMath.Propagate(other.State, TestBodies.MoonMu, once.Universe.Time - warped.Universe.Time);
            double parity = (pod.Position - atSame.Position).Magnitude;
            TestContext.WriteLine($"{steps} steps in {watch.ElapsedMilliseconds} ms: {error:E2} m off the analytic conic ({error / analytic.Position.Magnitude:E2} relative); " +
                                  $"{parity:E2} m off ×1000 ({pod.Situation})");
            Assert.That(pod.Situation, Is.EqualTo(Situation.Coasting));
            Assert.That(error / analytic.Position.Magnitude, Is.LessThan(1e-9), "1 day at ×1 = the analytic Kepler state");
            Assert.That(parity / analytic.Position.Magnitude, Is.LessThan(1e-9), "= the ×1000 result");
        }
    }
}
