using NUnit.Framework;
using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Orbits;
using Spatium.Core.Vehicles;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Core.Simulation
{
    /// <summary>
    /// Brief §C "Warp through the SOI change" / rules §12 warp parity: the reference change happens at the boundary whatever
    /// the warp — at ×1 (fixed steps, coasting) and at the top of the rails ladder (jumps split at the crossing), each run
    /// crosses at the root of |r_v − r_M| = ρ for its own state, and the states after it agree.
    /// <para>
    /// Measured: ×1 coasting re-propagates every 0.02 s step and drifts ~3.3e-5 m per step at r ≈ 3.3e8 m (~1e-13 relative per
    /// Kepler call; 9.8 cm over the 59 s before the crossing — pre-existing, outside the transition), which moves its crossing
    /// by ~6e-5 s. The comparison between the runs is bounded by that drift; each crossing is checked to 1e-6 s on its own.
    /// </para>
    /// </summary>
    public sealed class WarpThroughSoiTests
    {
        const double Span = 120.0;
        const int StepsBeforeCrossing = 2960;

        static StateVector Relative(TestSimulation sim)
        {
            // 60 s outside the Moon's sphere, falling in at 1.2 km/s relative.
            double soi = sim.Catalog.Get(TestBodies.Moon).SphereOfInfluenceRadius;
            var direction = new Vector3d(0.3, -0.8, 0.5).Normalized;
            return new StateVector(direction * (soi + 72_000.0), -direction * 1_200.0 + new Vector3d(40.0, 30.0, 0.0));
        }

        static VehicleState Arrive(TestSimulation sim, out double start)
        {
            start = TestBodies.GameEpoch;
            sim.Universe.Restore(start, 0, sim.Settings.FixedStep);
            StateVector inEarth = Relative(sim) + new KeplerEphemeris(sim.Catalog, sim.OrbitMath).StateRelativeToParent(TestBodies.Moon, start);
            VehicleState vehicle = sim.Spawn(TestParts.PodOnly(), inEarth.Position, inEarth.Velocity, QuaternionD.Identity, Situation.Coasting);
            sim.Universe.ActiveVehicleId = vehicle.Id;
            return vehicle;
        }

        /// <summary>The SOI entry time from <paramref name="state"/> (Earth frame) at <paramref name="time"/>, by an independent bisection.</summary>
        static double Crossing(TestSimulation sim, StateVector state, double time)
        {
            var ephemeris = new KeplerEphemeris(sim.Catalog, sim.OrbitMath);
            double soi = sim.Catalog.Get(TestBodies.Moon).SphereOfInfluenceRadius;
            double lo = 0, hi = Span;
            for (int i = 0; i < 200; i++)
            {
                double mid = 0.5 * (lo + hi);
                StateVector v = sim.OrbitMath.Propagate(state, TestBodies.EarthMu, mid);
                double d = (v.Position - ephemeris.StateRelativeToParent(TestBodies.Moon, time + mid).Position).Magnitude - soi;
                if (d > 0)
                {
                    lo = mid;
                }
                else
                {
                    hi = mid;
                }
            }

            return time + hi;
        }

        [Test]
        public void The_state_after_the_SOI_change_is_the_same_at_x1_and_at_maximum_rails_warp()
        {
            TestSimulation slow = TestSimulation.Earth();
            VehicleState a = Arrive(slow, out double start);
            slow.Steps(StepsBeforeCrossing);
            Assert.That(a.ReferenceBody, Is.EqualTo(TestBodies.Earth), "not yet");
            double slowCrossing = Crossing(slow, a.State, slow.Universe.Time);
            slow.Steps((int)System.Math.Round(Span / slow.Settings.FixedStep) - StepsBeforeCrossing);
            Assert.That(a.ReferenceBody, Is.EqualTo(TestBodies.Moon), "crossed at ×1");
            Assert.That(slow.Events.ReferenceChanges[0].Time, Is.EqualTo(slowCrossing).Within(1e-6), "×1 crosses at its own root");

            TestSimulation fast = TestSimulation.Earth();
            VehicleState b = Arrive(fast, out _);
            double fastCrossing = Crossing(fast, b.State, start);
            double end = start + Span;
            for (int frame = 0; frame < 100 && fast.Universe.Time < end; frame++)
            {
                fast.Clock.RequestWarpRate(fast.Settings.MaxWarpRate);
                fast.Coordinator.Advance((end - fast.Universe.Time) / fast.Settings.MaxWarpRate);
            }

            Assert.That(fast.Universe.Time, Is.EqualTo(end).Within(1e-6));
            Assert.That(b.ReferenceBody, Is.EqualTo(TestBodies.Moon), "crossed at maximum warp");
            Assert.That(fast.Events.ReferenceChanges.Count, Is.EqualTo(1));
            Assert.That(fast.Events.ReferenceChanges[0].Time, Is.EqualTo(fastCrossing).Within(1e-6), "maximum warp crosses at the root");

            Assert.That(slow.Events.ReferenceChanges[0].Time, Is.EqualTo(fast.Events.ReferenceChanges[0].Time).Within(1e-4), "bounded by the ×1 drift");
            Assert.That(Vector3d.Distance(a.Position, b.Position), Is.LessThan(0.25), "position, m (×1 drift ~0.2 m over 120 s)");
            Assert.That(Vector3d.Distance(a.Velocity, b.Velocity), Is.LessThan(1e-6), "velocity, m/s");
        }
    }
}
