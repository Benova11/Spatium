using NUnit.Framework;
using Spatium.Core.Math;
using Spatium.Core.Orbits;

namespace Spatium.Tests.EditMode.Core.Orbits
{
    public sealed class KeplerOrbitMathTests
    {
        const double Mu = TestBodies.EarthMu;
        const double Deg = MathD.DegreesToRadians;

        readonly IOrbitMath _math = new KeplerOrbitMath();

        static StateVector Circular(double radius, double inclination)
        {
            double v = System.Math.Sqrt(Mu / radius);
            return new StateVector(
                new Vector3d(radius, 0, 0),
                new Vector3d(0, v * System.Math.Cos(inclination), v * System.Math.Sin(inclination)));
        }

        /// <summary>A state at periapsis (on +X, moving in the XY plane rotated by <paramref name="inclination"/> about X).</summary>
        static StateVector AtPeriapsis(double periapsis, double eccentricity, double inclination)
        {
            double v = System.Math.Sqrt(Mu * (1 + eccentricity) / periapsis);
            return new StateVector(
                new Vector3d(periapsis, 0, 0),
                new Vector3d(0, v * System.Math.Cos(inclination), v * System.Math.Sin(inclination)));
        }

        static void AssertStateClose(StateVector expected, StateVector actual, double relative)
        {
            double dr = Vector3d.Distance(expected.Position, actual.Position) / expected.Position.Magnitude;
            double dv = Vector3d.Distance(expected.Velocity, actual.Velocity) / expected.Velocity.Magnitude;
            Assert.That(dr, Is.LessThan(relative), $"position: expected {expected.Position}, got {actual.Position}");
            Assert.That(dv, Is.LessThan(relative), $"velocity: expected {expected.Velocity}, got {actual.Velocity}");
        }

        [Test]
        public void Circular_LEO_period_matches_two_pi_root_a_cubed_over_mu()
        {
            const double r = 6.778e6;
            OrbitalElements el = _math.ElementsFromState(Circular(r, 51.6 * Deg), Mu, 0);

            double expected = 2 * System.Math.PI * System.Math.Sqrt(r * r * r / Mu); // ≈ 5553.6 s
            Assert.That(_math.Period(el, Mu), Is.EqualTo(expected).Within(1e-12).Percent);
            Assert.That(el.Eccentricity, Is.EqualTo(0.0).Within(1e-12));
        }

        [Test]
        public void Vis_viva_holds_at_both_apsides()
        {
            const double rp = 7.0e6, ra = 4.2e7;
            double a = 0.5 * (rp + ra);
            StateVector start = AtPeriapsis(rp, (ra - rp) / (ra + rp), 28.5 * Deg);
            Assert.That(start.Velocity.Magnitude, Is.EqualTo(System.Math.Sqrt(Mu * (2 / rp - 1 / a))).Within(1e-12).Percent);

            StateVector apo = _math.Propagate(start, Mu, _math.TimeToApoapsis(start, Mu));

            Assert.That(apo.Position.Magnitude, Is.EqualTo(ra).Within(1e-9).Percent);
            Assert.That(apo.Velocity.Magnitude, Is.EqualTo(System.Math.Sqrt(Mu * (2 / ra - 1 / a))).Within(1e-9).Percent);
        }

        static readonly object[] RoundTripCases =
        {
            new object[] { "inclined ellipse", AtPeriapsisRotated(7.2e6, 0.3, 40 * Deg, 1.0e3) },
            new object[] { "circular inclined", Circular(6.9e6, 63.4 * Deg) },
            new object[] { "circular equatorial", Circular(4.2164e7, 0.0) },
            new object[] { "equatorial ellipse", AtPeriapsisRotated(7.0e6, 0.5, 0.0, 2.0e3) },
            new object[] { "retrograde inclined", AtPeriapsisRotated(7.0e6, 0.1, 140 * Deg, 500.0) },
            new object[] { "retrograde equatorial", AtPeriapsisRotated(7.0e6, 0.2, System.Math.PI, 800.0) },
            new object[] { "circular retrograde equatorial", Circular(8.0e6, System.Math.PI) },
            new object[] { "hyperbola", AtPeriapsisRotated(7.0e6, 1.8, 30 * Deg, 1.5e3) },
            new object[] { "hyperbola inbound", AtPeriapsisRotated(7.0e6, 3.5, 100 * Deg, -4.0e3) },
        };

        static StateVector AtPeriapsisRotated(double rp, double e, double inclination, double dtFromPeriapsis)
        {
            StateVector s = new KeplerOrbitMath().Propagate(AtPeriapsis(rp, e, inclination), Mu, dtFromPeriapsis);
            // Rotate about Z so the node is not on +X.
            QuaternionD q = QuaternionD.AxisAngle(Vector3d.UnitZ, 1.234);
            return new StateVector(q.Rotate(s.Position), q.Rotate(s.Velocity));
        }

        [TestCaseSource(nameof(RoundTripCases))]
        public void State_to_elements_to_state_round_trips(string name, StateVector state)
        {
            const double t0 = 1.0e7;
            OrbitalElements el = _math.ElementsFromState(state, Mu, t0);
            AssertStateClose(state, _math.StateFromElements(el, Mu, t0), 1e-11);

            // Later on the same orbit, elements and propagation agree.
            AssertStateClose(_math.Propagate(state, Mu, 3000.0), _math.StateFromElements(el, Mu, t0 + 3000.0), 1e-9);
        }

        [Test]
        public void Elements_to_state_to_elements_round_trips()
        {
            var el = new OrbitalElements(2.5e7, 0.62, 33 * Deg, 211 * Deg, 77 * Deg, 2.2, 1000.0);
            OrbitalElements back = _math.ElementsFromState(_math.StateFromElements(el, Mu, 1000.0), Mu, 1000.0);

            Assert.That(back.SemiMajorAxis, Is.EqualTo(el.SemiMajorAxis).Within(1e-10).Percent);
            Assert.That(back.Eccentricity, Is.EqualTo(el.Eccentricity).Within(1e-12));
            Assert.That(back.Inclination, Is.EqualTo(el.Inclination).Within(1e-12));
            Assert.That(back.LongitudeOfAscendingNode, Is.EqualTo(el.LongitudeOfAscendingNode).Within(1e-12));
            Assert.That(back.ArgumentOfPeriapsis, Is.EqualTo(el.ArgumentOfPeriapsis).Within(1e-11));
            Assert.That(back.MeanAnomalyAtEpoch, Is.EqualTo(el.MeanAnomalyAtEpoch).Within(1e-11));
        }

        [Test]
        public void Degenerate_orbits_use_the_documented_conventions()
        {
            OrbitalElements equatorial = _math.ElementsFromState(AtPeriapsisRotated(7.0e6, 0.5, 0.0, 0.0), Mu, 0);
            Assert.That(equatorial.Inclination, Is.EqualTo(0.0).Within(1e-15));
            Assert.That(equatorial.LongitudeOfAscendingNode, Is.EqualTo(0.0));
            Assert.That(equatorial.ArgumentOfPeriapsis, Is.EqualTo(1.234).Within(1e-12), "ω measured from +X");

            OrbitalElements circular = _math.ElementsFromState(Circular(7.0e6, 30 * Deg), Mu, 0);
            Assert.That(circular.Eccentricity, Is.EqualTo(0.0));
            Assert.That(circular.ArgumentOfPeriapsis, Is.EqualTo(0.0));
        }

        [Test]
        public void One_period_returns_to_the_start_including_in_many_small_steps()
        {
            StateVector start = AtPeriapsisRotated(7.0e6, 0.7, 63 * Deg, 1234.0);
            double period = _math.Period(_math.ElementsFromState(start, Mu, 0), Mu);

            AssertStateClose(start, _math.Propagate(start, Mu, period), 1e-9);

            StateVector s = start;
            const int steps = 1000;
            for (int i = 0; i < steps; i++)
            {
                s = _math.Propagate(s, Mu, period / steps);
            }

            AssertStateClose(start, s, 1e-9);
        }

        [Test]
        public void Many_revolutions_lose_no_precision()
        {
            const double rp = 7.0e6, ra = 4.2e7;
            StateVector start = AtPeriapsis(rp, (ra - rp) / (ra + rp), 10 * Deg);
            double period = _math.Period(_math.ElementsFromState(start, Mu, 0), Mu);

            // 100 000.5 revolutions from periapsis lands on apoapsis.
            StateVector end = _math.Propagate(start, Mu, 100_000.5 * period);
            Assert.That(end.Position.Magnitude, Is.EqualTo(ra).Within(1e-7).Percent);
        }

        [TestCase(7.0e6, 0.0)]
        [TestCase(7.0e6, 0.9)]
        [TestCase(7.0e6, 1.0)]
        [TestCase(7.0e6, 2.5)]
        public void Energy_and_angular_momentum_are_conserved_and_negative_dt_round_trips(double rp, double e)
        {
            StateVector start = AtPeriapsisRotated(rp, e, 35 * Deg, -700.0);
            double energy = _math.SpecificEnergy(start, Mu);
            Vector3d h = Vector3d.Cross(start.Position, start.Velocity);
            double scaleEnergy = Mu / rp;

            foreach (double dt in new[] { 1.0, 600.0, 5.0e3, 4.0e4, 3.0e5, 3.0e7, -2.0e3 })
            {
                StateVector s = _math.Propagate(start, Mu, dt);
                Assert.That(System.Math.Abs(_math.SpecificEnergy(s, Mu) - energy) / scaleEnergy, Is.LessThan(1e-11), $"energy at dt={dt}");
                Vector3d hs = Vector3d.Cross(s.Position, s.Velocity);
                Assert.That(Vector3d.Distance(h, hs) / h.Magnitude, Is.LessThan(1e-11), $"h at dt={dt}");

                // Coming back from far out on an open orbit is conditioned by the distance ratio: allow 1e-9 of it.
                double conditioning = System.Math.Max(1.0, s.Position.Magnitude / start.Position.Magnitude);
                AssertStateClose(start, _math.Propagate(s, Mu, -dt), 1e-9 * conditioning);
            }
        }

        [Test]
        public void Parabolic_flight_matches_Barkers_equation()
        {
            const double rp = 7.0e6;
            StateVector start = AtPeriapsis(rp, 1.0, 0.0);
            double p = 2 * rp;
            foreach (double nu in new[] { 0.5, 1.5, 2.5, -2.0 })
            {
                double d = System.Math.Tan(nu / 2);
                double t = 0.5 * System.Math.Sqrt(p * p * p / Mu) * (d + d * d * d / 3);
                StateVector s = _math.Propagate(start, Mu, t);
                Assert.That(s.Position.Magnitude, Is.EqualTo(p / (1 + System.Math.Cos(nu))).Within(1e-9).Percent, $"ν={nu}");
                Assert.That(System.Math.Atan2(s.Position.Y, s.Position.X), Is.EqualTo(nu).Within(1e-9), $"ν={nu}");
            }
        }

        [Test]
        public void Hyperbolic_flyby_turns_by_two_arcsin_one_over_e()
        {
            const double rp = 7.0e6, e = 1.6;
            StateVector peri = AtPeriapsis(rp, e, 20 * Deg);
            double vInf = System.Math.Sqrt(Mu * (e - 1) / rp);

            // Far out on both legs (~1e4 periapsis radii) the velocity is within 1e-3 rad of the asymptote.
            const double dt = 2.0e6;
            StateVector outbound = _math.Propagate(peri, Mu, dt);
            StateVector inbound = _math.Propagate(peri, Mu, -dt);

            double turn = Vector3d.Angle(inbound.Velocity, outbound.Velocity);
            Assert.That(turn, Is.EqualTo(2 * System.Math.Asin(1 / e)).Within(2e-3));
            Assert.That(outbound.Velocity.Magnitude, Is.EqualTo(vInf).Within(0.5).Percent);
            // True anomaly approaches but never passes the asymptote's acos(−1/e).
            double nu = _math.TrueAnomalyOf(outbound, Mu);
            Assert.That(nu, Is.LessThan(System.Math.Acos(-1 / e)).And.GreaterThan(System.Math.Acos(-1 / e) - 2e-2));
        }

        [Test]
        public void Hohmann_transfer_LEO_to_GEO_takes_half_the_transfer_period()
        {
            const double r1 = 6.678e6, r2 = 4.2164e7;
            double a = 0.5 * (r1 + r2);
            StateVector burn = AtPeriapsis(r1, (r2 - r1) / (r2 + r1), 0.0);
            double expected = System.Math.PI * System.Math.Sqrt(a * a * a / Mu); // ≈ 18 990 s

            Assert.That(_math.TimeToApoapsis(burn, Mu), Is.EqualTo(expected).Within(1e-9).Percent);
            Assert.That(_math.TryGetTimeToRadius(burn, Mu, r2, RadialDirection.Outward, out double dt), Is.True);
            Assert.That(dt, Is.EqualTo(expected).Within(1e-6).Percent);
            // Hohmann first burn: Δv = √(μ/r1)(√(2r2/(r1+r2)) − 1) ≈ 2.43 km/s.
            double dv = burn.Velocity.Magnitude - System.Math.Sqrt(Mu / r1);
            Assert.That(dv, Is.EqualTo(System.Math.Sqrt(Mu / r1) * (System.Math.Sqrt(2 * r2 / (r1 + r2)) - 1)).Within(1e-9).Percent);
        }

        [Test]
        public void Time_to_radius_a_matches_eccentric_anomaly_quarter_turns()
        {
            // r = a where E = ±π/2, so t = (π/2 − e)/n outward and (3π/2 + e)/n inward from periapsis.
            const double rp = 7.0e6, e = 0.4;
            double a = rp / (1 - e);
            double n = System.Math.Sqrt(Mu / (a * a * a));
            StateVector peri = AtPeriapsis(rp, e, 0.3);

            Assert.That(_math.TryGetTimeToRadius(peri, Mu, a, RadialDirection.Outward, out double outward), Is.True);
            Assert.That(_math.TryGetTimeToRadius(peri, Mu, a, RadialDirection.Inward, out double inward), Is.True);
            Assert.That(outward, Is.EqualTo((System.Math.PI / 2 - e) / n).Within(1e-9).Percent);
            Assert.That(inward, Is.EqualTo((3 * System.Math.PI / 2 + e) / n).Within(1e-9).Percent);
            Assert.That(_math.TryGetTimeToRadius(peri, Mu, 2 * a * (1 + e), RadialDirection.Outward, out _), Is.False, "beyond apoapsis");
        }

        [Test]
        public void Keplers_equation_matches_a_published_solution()
        {
            // Vallado, Fundamentals of Astrodynamics, Example 2-1: M = 235.4°, e = 0.4 → E = 220.512074767522°.
            double eccentric = _math.EccentricAnomalyFromMean(235.4 * Deg, 0.4);
            Assert.That(MathD.WrapTwoPi(eccentric), Is.EqualTo(220.512074767522 * Deg).Within(1e-12));

            // Hyperbolic: e·sinh F − F = M holds to round-off for a large M.
            double f = _math.EccentricAnomalyFromMean(1.0e4, 1.05);
            Assert.That(1.05 * System.Math.Sinh(f) - f, Is.EqualTo(1.0e4).Within(1e-10).Percent);
        }

        [TestCase(1.0 - 1e-9)]
        [TestCase(1.0 + 1e-9)]
        [TestCase(1.0)]
        public void Near_parabolic_elements_round_trip_and_propagate_without_NaN(double eccentricity)
        {
            // Periapsis 7000 km, speed √(μ(1+e)/r_p): a ≈ ∓3.5e15 m (∞ at e = 1, which the elements floor to |e² − 1| = 2e-10).
            const double rp = 7.0e6;
            StateVector peri = AtPeriapsis(rp, eccentricity, 0.4);
            StateVector before = _math.Propagate(peri, Mu, -2000);     // on the way in
            OrbitalElements elements = _math.ElementsFromState(before, Mu, 100.0);

            Assert.That(double.IsNaN(elements.SemiMajorAxis) || double.IsInfinity(elements.SemiMajorAxis), Is.False, "finite a");
            Assert.That(_math.PeriapsisRadius(elements), Is.EqualTo(rp).Within(1e-4).Percent, "periapsis kept to 1e-6 (a(1 − e) loses digits as e → 1)");

            AssertStateClose(before, _math.StateFromElements(elements, Mu, 100.0), 1e-6);
            AssertStateClose(peri, _math.StateFromElements(elements, Mu, 2100.0), 1e-6);
            AssertStateClose(_math.Propagate(before, Mu, 9000), _math.StateFromElements(elements, Mu, 9100.0), 1e-6);
        }
    }
}
