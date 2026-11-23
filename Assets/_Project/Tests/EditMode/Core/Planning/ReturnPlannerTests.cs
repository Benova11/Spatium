using NUnit.Framework;
using Spatium.Core.Math;
using Spatium.Core.Orbits;
using Spatium.Core.Planning;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Core.Planning
{
    /// <summary>
    /// The return planner (M5 brief §B, acceptance §H "TEI vs TOF, planar catalog"): from a 100 km circular lunar orbit in the Moon's orbit
    /// plane on the brief's planar Earth–Moon catalog (Moon on a 384,748 km circle), the proposed TEI for a return of 2.52 d and 2.94 d to
    /// γ_EI −6.5° at 121.9 km is the minimum-Δv family: 996.4 and 894.6 m/s (± 0.5; A7), entering the asked time after the burn
    /// (±0.02 d), at −6.5°. And a correction proposed on the way home puts a perturbed return back on −6.5° with the least Δv.
    /// </summary>
    public sealed class ReturnPlannerTests
    {
        const double Deg = MathD.DegreesToRadians, Day = 86400.0;

        static StateVector LowLunarOrbit()
        {
            double r = TestBodies.MoonRadius + 100e3;
            return new StateVector(new Vector3d(r, 0, 0), new Vector3d(0, System.Math.Sqrt(TestBodies.MoonMu / r), 0));
        }

        /// <summary>
        /// Against the astrodynamicist's independent solution (S5 T9, review A7: 100 km LLO, γ_EI −6.50°, the planar catalog): 996.42 m/s at
        /// 2.52 d and 894.57 m/s at 2.94 d. The brief's 1,000 / 900 table was 4–5 m/s high; the planner was right.
        /// </summary>
        [TestCase(2.52, 996.4)]
        [TestCase(2.94, 894.6)]
        public void TEI_for_a_return_time_matches_the_brief_table(double days, double deltaV)
        {
            TestSimulation sim = TestSimulation.PlanarVacuum(null);
            double now = sim.Universe.Time;
            ReturnProposal tei = sim.ReturnPlanner.Propose(PlanarTestBodies.Moon, LowLunarOrbit(), now, now + 600.0, days * Day);
            TestContext.WriteLine($"{days} d: {tei}; return {(tei.EntryTime - tei.NodeTime) / Day:F4} d");
            Assert.That(tei.Found, Is.True);
            Assert.That(tei.DeltaV, Is.EqualTo(deltaV).Within(0.5), "independent planar patched-conic solution (A7)");
            Assert.That((tei.EntryTime - tei.NodeTime) / Day, Is.EqualTo(days).Within(0.02), "TEI → EI");
            Assert.That(tei.FlightPathAngle, Is.EqualTo(-6.5 * Deg).Within(0.02 * Deg), "γ_EI at 121.9 km");
        }

        /// <summary>
        /// A return 0.4 m/s short of its TEI (≈ −60 km of perigee, γ several degrees shallow, brief §B sensitivities): a correction one day out
        /// brings γ_EI back to −6.5° (±0.02°) with well under a metre per second (∂h_p/∂v_t ≈ 36 km per m/s at 200 Mm).
        /// </summary>
        [Test]
        public void A_correction_on_the_way_home_restores_the_entry_angle()
        {
            TestSimulation sim = TestSimulation.PlanarVacuum(null);
            double now = sim.Universe.Time;
            ReturnProposal tei = sim.ReturnPlanner.Propose(PlanarTestBodies.Moon, LowLunarOrbit(), now, now + 600.0, 2.7 * Day);
            Assert.That(tei.Found, Is.True);

            // Fly the burn impulsively, 0.4 m/s short, then coast a day.
            StateVector orbit = sim.OrbitMath.Propagate(LowLunarOrbit(), TestBodies.MoonMu, tei.NodeTime - now);
            var burnt = new StateVector(orbit.Position, orbit.Velocity + orbit.Velocity.Normalized * (tei.Prograde - 0.4));
            ReturnProposal mcc = sim.ReturnPlanner.Correct(PlanarTestBodies.Moon, burnt, tei.NodeTime, tei.NodeTime + Day);
            TestContext.WriteLine($"short TEI then correction: {mcc}");
            Assert.That(mcc.Found, Is.True);
            Assert.That(mcc.FlightPathAngle, Is.EqualTo(-6.5 * Deg).Within(0.02 * Deg));
            Assert.That(mcc.DeltaV, Is.LessThan(1.0), "a day out, a fraction of a metre per second");
        }
    }
}
