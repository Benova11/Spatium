using NUnit.Framework;
using Spatium.Core.Contact;

namespace Spatium.Tests.EditMode.Core.Contact
{
    /// <summary>
    /// The any-regime stop (<see cref="StopTrajectory"/>): in vertical flight it is the rocket equation's closed form
    /// (<see cref="StopBurn"/>: v(t) = c·ln(m₀/m) − g·t − u), with and without a spool-up; with no spool and no gravity the Δv it spends is the speed.
    /// </summary>
    public sealed class StopTrajectoryTests
    {
        const double Thrust = 150e3, MassFlow = 43.1, Mass = 30e3, MoonG = 1.62;

        [TestCase(30.0, 0.0)]
        [TestCase(120.0, 0.0)]
        [TestCase(60.0, 1.5)]
        public void A_vertical_stop_is_the_closed_form(double descent, double spool)
        {
            StopTrajectory stop = StopTrajectory.Integrate(-descent, 0.0, Thrust, MassFlow, Mass, MoonG, spool);
            var closed = new StopBurn(Thrust, MassFlow, Mass, MoonG, 0.0);
            Assert.That(stop.CanStop, Is.True);
            if (spool == 0.0)
            {
                Assert.That(stop.HeightLost, Is.EqualTo(closed.HeightLost(descent)).Within(1e-3 * closed.HeightLost(descent)));
                Assert.That(stop.Time, Is.EqualTo(closed.StopTime(descent)).Within(1e-3 * closed.StopTime(descent)));
            }
            else
            {
                // A linear spool-up: more height lost than an instant start, less than coasting the whole spool (StopBurn's allowance).
                var coastingSpool = new StopBurn(Thrust, MassFlow, Mass, MoonG, spool);
                Assert.That(stop.HeightLost, Is.InRange(closed.HeightLost(descent), coastingSpool.HeightLost(descent)));
            }
        }

        [Test]
        public void Without_gravity_or_spool_the_stop_spends_the_speed()
        {
            StopTrajectory stop = StopTrajectory.Integrate(-20.0, 50.0, Thrust, MassFlow, Mass, 0.0, 0.0);
            Assert.That(stop.CanStop, Is.True);
            Assert.That(stop.DeltaV, Is.EqualTo(System.Math.Sqrt(20.0 * 20.0 + 50.0 * 50.0)).Within(0.01));
        }

        [TestCase(40.0, 3.6, 2000.0)]
        [TestCase(120.0, 5.0, 8000.0)]
        public void A_vertical_fall_at_constant_mass_stops_at_the_closed_form_height(double descent, double acceleration, double ground)
        {
            // UX gate blocker 1: constant a_max and g, no mass flow — the stop ends v²/(2(a − g)) below, i.e. h − v²/(2(a − g)) above the ground.
            StopTrajectory stop = StopTrajectory.Integrate(-descent, 0.0, acceleration * Mass, 0.0, Mass, MoonG, 0.0, double.PositiveInfinity,
                double.PositiveInfinity, ground);
            double lost = descent * descent / (2.0 * (acceleration - MoonG));
            Assert.That(stop.CanStop, Is.True);
            Assert.That(stop.HeightLost, Is.EqualTo(lost).Within(1e-6 * lost));
            Assert.That(ground - stop.HeightLost, Is.EqualTo(ground - lost).Within(1e-6 * lost), "the clearance above the terrain");
            Assert.That(stop.ReachesGround, Is.False);
        }

        [Test]
        public void A_vertical_fall_too_fast_to_stop_reaches_the_ground_at_the_closed_form_time_and_speed()
        {
            // 300 m/s down at 5 km, a = 3.6 m/s², g = 1.62: the stop needs 22.7 km — it meets the ground at √(v² − 2(a − g)h) = 264.9 m/s,
            // after (v − v_g)/(a − g) = 17.7 s.
            const double v = 300.0, a = 3.6, h = 5000.0;
            StopTrajectory stop = StopTrajectory.Integrate(-v, 0.0, a * Mass, 0.0, Mass, MoonG, 0.0, double.PositiveInfinity, double.PositiveInfinity, h);
            double speed = System.Math.Sqrt(v * v - 2.0 * (a - MoonG) * h);
            Assert.That(stop.HeightLost, Is.GreaterThan(h), "it cannot stop above the terrain");
            Assert.That(stop.ReachesGround, Is.True);
            Assert.That(stop.GroundSpeed, Is.EqualTo(speed).Within(0.5));
            Assert.That(stop.GroundTime, Is.EqualTo((v - speed) / (a - MoonG)).Within(0.1));
        }

        [Test]
        public void The_reference_descent_braking_state_stops_well_above_the_terrain()
        {
            // UX gate blocker 1 (RT 16b): BRAKING at 13.9 km (RDR 16.1 km), VS −33.1 m/s, HS 953.7 m/s, full thrust 3.6 m/s² (ACC 0.33 g at
            // THR 90 %), Isp ≈ 311 s, radius 1 753 km. Thrust held plain retrograde sinks 24.5 km (the false warning); carrying the weight, the
            // stop ends ~4.2 km lower (a straight line at γ = −2.0° over ~122 km) — STOP ≈ +11.9 km above the terrain.
            // The steering holds the net acceleration along −v̂, so the path is the straight line of the starting velocity: height lost over
            // downrange is 33.1 / 953.7 exactly — here, on the curved Moon with the mass falling, because the centrifugal relief and the mass
            // change only the deceleration's size, never its direction (to rounding).
            const double mass = 15000.0, thrust = 3.6 * mass, exhaust = 3050.0, radar = 16100.0;
            StopTrajectory stop = StopTrajectory.Integrate(-33.1, 953.7, thrust, thrust / exhaust, mass, MoonG, 0.0, 1753.4e3, double.PositiveInfinity, radar);
            TestContext.WriteLine($"lost {stop.HeightLost:F0} m over {stop.Downrange / 1000:F1} km in {stop.Time:F0} s");
            Assert.That(stop.CanStop, Is.True);
            Assert.That(stop.ReachesGround, Is.False);
            Assert.That(stop.HeightLost / stop.Downrange, Is.EqualTo(33.1 / 953.7).Within(1e-6 * 33.1 / 953.7), "down the starting velocity's line");
            Assert.That(radar - stop.HeightLost, Is.GreaterThan(10000.0), "no warning, with margin");
        }

        [Test]
        public void A_level_stop_at_a_thrust_to_weight_of_1_02_is_sized_by_the_steered_deceleration_and_stops()
        {
            // S6 fix-batch gate-4 S4: level at 50 m/s over flat ground, T/W 1.02, constant mass, no spool. Holding the weight, the level
            // deceleration is √(a_T² − g²) = 0.201 g — five times less than a_T, which the step budget used to be sized by (1,013 steps
            // needed of 1,000: a false "cannot stop"). The stop: v²/(2√(a_T² − g²)) = 3,839 m downrange, none of it lost in height.
            const double v = 50.0, g = MoonG, aT = 1.02 * g;
            StopTrajectory stop = StopTrajectory.Integrate(0.0, v, aT * Mass, 0.0, Mass, g, 0.0);
            double level = System.Math.Sqrt(aT * aT - g * g);
            Assert.That(stop.Known, Is.True, "an answer within the budget");
            Assert.That(stop.CanStop, Is.True);
            Assert.That(stop.Downrange, Is.EqualTo(v * v / (2.0 * level)).Within(1e-6 * v * v / (2.0 * level)));
            Assert.That(stop.Time, Is.EqualTo(v / level).Within(1e-6 * v / level));
            Assert.That(stop.HeightLost, Is.EqualTo(0.0).Within(1e-9));
        }

        [TestCase(0.0)]
        [TestCase(-2.0)]
        public void At_PDI_the_stop_runs_down_the_near_level_line_and_loses_only_its_sink_share_of_the_downrange(double vertical)
        {
            // UX gate re-run (S6): STOP read +16.2 km with RDR 16.2 km at PDI. PDI is the descent orbit's periapsis: HS ≈ 1,690 m/s at 16.2 km,
            // g 1.59 m/s² there, v²/r = 1.63 m/s² — the effective weight is about nil (slightly negative), and at 3.6 m/s² full thrust holds
            // the line all the way down as the relief fades (√(a_T² − g²) > 0 throughout). The stop runs down the starting velocity's line:
            // level at a level start, so nothing is lost and STOP = RDR is the model's answer, not a degenerate result; with a 2 m/s sink it
            // loses downrange × 2/1690 (≈ 0.3 km over ~300 km). Neither runs out of steps.
            const double mass = 15000.0, thrust = 3.6 * mass, exhaust = 3050.0, radar = 16200.0, horizontal = 1690.0;
            const double radius = 1737.4e3 + radar, g = 1.62 * (1737.4e3 / radius) * (1737.4e3 / radius);
            StopTrajectory stop = StopTrajectory.Integrate(vertical, horizontal, thrust, thrust / exhaust, mass, g, 0.0, radius, double.PositiveInfinity, radar);
            TestContext.WriteLine($"sink {-vertical} m/s: lost {stop.HeightLost:F1} m over {stop.Downrange / 1000:F1} km in {stop.Time:F0} s");
            Assert.That(stop.Known, Is.True);
            Assert.That(stop.CanStop, Is.True);
            Assert.That(stop.ReachesGround, Is.False);
            Assert.That(stop.Downrange, Is.InRange(250e3, horizontal * horizontal / (2.0 * 3.6)), "between the mass-falling and constant-mass bounds");
            Assert.That(stop.HeightLost, Is.EqualTo(-vertical / horizontal * stop.Downrange).Within(1e-6 * stop.Downrange), "the sink's share of the line");
        }

        [Test]
        public void A_braking_stop_too_low_to_hold_the_line_warns()
        {
            // The same braking at 2 km over the ground: down the line it needs ~4.2 km — it reaches the terrain still moving.
            const double mass = 15000.0, thrust = 3.6 * mass, exhaust = 3050.0, radar = 2000.0;
            StopTrajectory stop = StopTrajectory.Integrate(-33.1, 953.7, thrust, thrust / exhaust, mass, MoonG, 0.0, 1753.4e3, double.PositiveInfinity, radar);
            Assert.That(stop.HeightLost, Is.GreaterThan(radar));
            Assert.That(stop.ReachesGround, Is.True);
            Assert.That(stop.GroundSpeed, Is.GreaterThan(100.0));
        }
    }
}
