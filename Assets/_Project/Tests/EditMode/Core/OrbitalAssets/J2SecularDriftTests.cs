using NUnit.Framework;
using Spatium.Core.Math;
using Spatium.Core.OrbitalAssets;
using Spatium.Core.Orbits;

namespace Spatium.Tests.EditMode.Core.OrbitalAssets
{
    /// <summary>
    /// The J₂ secular ephemeris against the closed-form rates, measured from the states it returns (the orbit's normal, node and
    /// periapsis direction against the Earth's tilted pole) — not from the drift's own numbers.
    /// <para>
    /// From first principles (averaged Lagrange equations, first order in J₂), with μ = 3.986004418e14 m³/s², J₂ = 1.08262668e-3,
    /// R = 6 378 137 m, n = √(μ/a³), p = a(1 − e²), k = n·J₂·(R/p)²:
    /// dΩ/dt = −(3/2)·k·cos i, dω/dt = (3/4)·k·(5cos²i − 1), dM/dt − n = (3/4)·k·√(1 − e²)·(3cos²i − 1).
    /// </para>
    /// </summary>
    public sealed class J2SecularDriftTests
    {
        const double Mu = TestBodies.EarthMu;
        const double Deg = AssetRig.Deg;
        const double Day = TestBodies.Day;
        const double Epoch = TestBodies.GameEpoch;

        /// <summary>The node's and the periapsis's motion over one day, °/day, read from the states.</summary>
        static void Measure(AssetRig rig, OrbitalAssetRecord record, out double nodeRate, out double apsisRate)
        {
            StateVector before = rig.WithJ2.StateAt(record.Id, Epoch);
            StateVector after = rig.WithJ2.StateAt(record.Id, Epoch + Day);
            nodeRate = AssetRig.AngleAbout(rig.Pole, AssetRig.Node(before, rig.Pole), AssetRig.Node(after, rig.Pole)) / Deg;
            apsisRate = MathD.WrapPi(
                AssetRig.AngleFromNode(after, rig.Pole, AssetRig.EccentricityVector(after, Mu)) -
                AssetRig.AngleFromNode(before, rig.Pole, AssetRig.EccentricityVector(before, Mu))) / Deg;
        }

        [Test]
        public void A_sun_synchronous_orbit_turns_its_plane_east_once_a_year()
        {
            // 800 km: a = 7 178 137 m, n = 1.0381289e-3 rad/s, (R/a)² = 0.789510, so (3/2)·n·J₂·(R/a)² = 1.33100e-6 rad/s = 6.58904°/day.
            // The Sun's mean motion is 360°/365.2422 d = 0.985647°/day, so cos i = −0.985647/6.58904 = −0.149589 → i = 98.6031°.
            // (The textbook sun-synchronous inclination at 800 km.) At exactly 98.6031°: +0.985646°/day.
            var rig = new AssetRig();
            OrbitalAssetRecord record = rig.Launch(AssetRig.Orbit(AssetRig.EarthJ2Radius + 800e3, 0, 98.6031 * Deg, new OrbitPlacement(1.0, 0, 0.5)), Epoch);

            Measure(rig, record, out double nodeRate, out _);
            Assert.That(nodeRate, Is.EqualTo(0.985646).Within(2e-6));
            Assert.That(nodeRate * 365.2422, Is.EqualTo(360.0).Within(0.01), "once round in a year");
        }

        [Test]
        public void An_ISS_like_orbit_regresses_five_degrees_a_day()
        {
            // 420 km, 51.64°: a = 6 798 137 m, n = 1.1263776e-3 rad/s, (R/a)² = 0.880255;
            // dΩ/dt = −(3/2)·n·J₂·(R/a)²·cos 51.64° = −9.9925e-7 rad/s = −4.94664°/day (the ISS's observed ≈ −5°/day).
            var rig = new AssetRig();
            OrbitalAssetRecord record = rig.Launch(AssetRig.Orbit(AssetRig.EarthJ2Radius + 420e3, 0, 51.64 * Deg, new OrbitPlacement(4.0, 0, 2.0)), Epoch);

            Measure(rig, record, out double nodeRate, out _);
            Assert.That(nodeRate, Is.EqualTo(-4.946641).Within(2e-6));

            // The plane only turns about the pole: its tilt to the equator and the orbit's size are untouched after a year.
            StateVector later = rig.WithJ2.StateAt(record.Id, Epoch + 365 * Day);
            Assert.That(System.Math.Acos(Vector3d.Dot(AssetRig.Normal(later), rig.Pole)), Is.EqualTo(51.64 * Deg).Within(1e-10));
            Assert.That(later.Position.Magnitude, Is.EqualTo(AssetRig.EarthJ2Radius + 420e3).Within(1e-4));
        }

        [Test]
        public void The_ellipse_turns_in_its_plane_and_stands_still_at_the_critical_inclination()
        {
            var rig = new AssetRig();

            // a = 7 000 km, e = 0.05, i = 30°: p = 6 982 500 m, k = n·J₂·(R/p)² = 9.7373e-7 rad/s;
            // dΩ/dt = −(3/2)·k·cos 30° = −6.26217°/day; dω/dt = (3/4)·k·(5·0.75 − 1) = +9.94252°/day.
            OrbitalAssetRecord low = rig.Launch(AssetRig.Orbit(7.0e6, 0.05, 30 * Deg, new OrbitPlacement(0.4, 1.1, 0.2)), Epoch);
            Measure(rig, low, out double nodeRate, out double apsisRate);
            Assert.That(nodeRate, Is.EqualTo(-6.262167).Within(2e-6));
            Assert.That(apsisRate, Is.EqualTo(9.942525).Within(2e-6));

            // Molniya-like: a = 26 554 km, e = 0.72, i = acos(1/√5) = 63.4349° where 5cos²i − 1 = 0: the apsides do not move,
            // the node still regresses −(3/2)·k·cos i = −0.130482°/day.
            OrbitalAssetRecord molniya = rig.Launch(
                AssetRig.Orbit(2.6554e7, 0.72, System.Math.Acos(System.Math.Sqrt(0.2)), new OrbitPlacement(2.0, 4.7, 0.0)), Epoch);
            Measure(rig, molniya, out nodeRate, out apsisRate);
            Assert.That(nodeRate, Is.EqualTo(-0.130482).Within(2e-6));
            Assert.That(apsisRate, Is.EqualTo(0).Within(1e-9));
        }

        [Test]
        public void An_equatorial_circular_orbit_runs_ahead_by_three_n_J2_R_over_a_squared()
        {
            // i = 0, e = 0: the three rates add along the one equator: (−3/2 + 3 + 3/2)·k = 3·n·J₂·(R/a)².
            // a = 7 000 km: n = 1.0780e-3 rad/s, (R/a)² = 0.830225 → 2.9068e-6 rad/s (14.3896°/day) on top of n.
            var rig = new AssetRig();
            const double a = 7.0e6, dt = 1000.0;
            OrbitalAssetRecord record = rig.Launch(AssetRig.Orbit(a, 0, 0, new OrbitPlacement(0, 0, 0)), Epoch);

            double n = System.Math.Sqrt(Mu / (a * a * a));
            double ratio = AssetRig.EarthJ2Radius / a;
            double expected = (n + 3 * n * AssetRig.EarthJ2 * ratio * ratio) * dt;
            double swept = AssetRig.AngleAbout(rig.Pole, rig.WithJ2.StateAt(record.Id, Epoch).Position, rig.WithJ2.StateAt(record.Id, Epoch + dt).Position);
            Assert.That(swept, Is.EqualTo(expected).Within(1e-9));
            Assert.That(expected - n * dt, Is.EqualTo(14.3896 * Deg * dt / Day).Within(1e-7), "the hand figure");
        }

        [Test]
        public void A_body_without_listed_oblateness_keeps_the_two_body_orbit_exactly()
        {
            var rig = new AssetRig();
            OrbitalAssetRecord record = rig.Recorder.FromOrbit(rig.Registry.Reserve(1), "probe", TestBodies.Moon,
                new EquatorialOrbit(200e3, 100e3, 70 * Deg, new OrbitPlacement(1, 2, 3)), Epoch);
            Assert.That(rig.WithJ2.StateOf(record, Epoch + 40 * Day), Is.EqualTo(rig.Ephemeris.StateOf(record, Epoch + 40 * Day)));
        }
    }
}
