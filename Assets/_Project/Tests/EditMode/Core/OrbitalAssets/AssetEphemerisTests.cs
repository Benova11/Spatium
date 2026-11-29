using System.Collections.Generic;
using NUnit.Framework;
using Spatium.Core.Bodies;
using Spatium.Core.Gravity;
using Spatium.Core.Math;
using Spatium.Core.OrbitalAssets;
using Spatium.Core.Orbits;

namespace Spatium.Tests.EditMode.Core.OrbitalAssets
{
    /// <summary>The two-body asset ephemeris: closure after a period, agreement with a vehicle on rails, determinism, the ground track.</summary>
    public sealed class AssetEphemerisTests
    {
        const double Mu = TestBodies.EarthMu;
        const double Deg = AssetRig.Deg;
        const double Epoch = TestBodies.GameEpoch;

        /// <summary>
        /// The floor every position tolerance here stands on: at the game's epoch (9.8e8 s after J2000) a <c>double</c> time is quantised
        /// to 2⁻²³ s = 1.19e-7 s, and a satellite at 7.8 km/s moves 0.93 mm in that. Nothing times-like can be placed better than ~1 mm.
        /// </summary>
        const double TimeQuantumMetres = 1.0e-3;

        /// <summary>An ISS-like but eccentric orbit about the Earth: perigee 6 778 km, e = 0.1, tilted 51.6° to the shared XY plane.</summary>
        static StateVector Start()
        {
            const double periapsis = 6.778e6, e = 0.1;
            double v = System.Math.Sqrt(Mu * (1 + e) / periapsis);
            return new StateVector(new Vector3d(periapsis, 0, 0), new Vector3d(0, v * System.Math.Cos(51.6 * Deg), v * System.Math.Sin(51.6 * Deg)));
        }

        [Test]
        public void After_one_period_and_after_a_thousand_the_asset_is_back_where_it_started()
        {
            var rig = new AssetRig();
            OrbitalAssetRecord record = rig.Recorder.FromState(rig.Registry.Reserve(1), "satellite", TestBodies.Earth, Start(), Epoch);
            rig.Registry.Add(record);

            // a = rp/(1 − e); T = 2π√(a³/μ) ≈ 6 504 s.
            double a = 6.778e6 / 0.9, period = MathD.TwoPi * System.Math.Sqrt(a * a * a / Mu);
            StateVector start = rig.Ephemeris.StateAt(record.Id, Epoch);
            Assert.That(Vector3d.Distance(start.Position, Start().Position), Is.LessThan(1e-6), "the record reproduces the captured state (1e-13 relative)");

            // One period: the time quantum (≈1 mm, above) dominates; the mean anomaly's own rounding (n·T·2⁻⁵², ~1e-8 m) is far below it.
            StateVector once = rig.Ephemeris.StateAt(record.Id, Epoch + period);
            Assert.That(Vector3d.Distance(once.Position, start.Position), Is.LessThan(3 * TimeQuantumMetres));
            Assert.That(Vector3d.Distance(once.Velocity, start.Velocity), Is.LessThan(1e-5));

            // A thousand periods (75 days): n·Δt ≈ 6 283 rad carries 2⁻⁵² relative rounding ≈ 1.4e-12 rad ≈ 1e-5 m: still the time quantum.
            StateVector later = rig.Ephemeris.StateAt(record.Id, Epoch + 1000 * period);
            Assert.That(Vector3d.Distance(later.Position, start.Position), Is.LessThan(3 * TimeQuantumMetres));
        }

        [Test]
        public void Over_thirty_days_it_stays_with_a_vehicle_coasting_on_rails()
        {
            var rig = new AssetRig();
            IGravityModel rails = new PatchedConicsGravityModel(rig.Catalog, new KeplerEphemeris(rig.Catalog, rig.Orbits), rig.Orbits);
            OrbitalAssetRecord record = rig.Recorder.FromState(rig.Registry.Reserve(1), "upper-stage", TestBodies.Earth, Start(), Epoch);
            rig.Registry.Add(record);

            // The rails path propagates the state by universal variables; the record goes through elements and Kepler's equation: two
            // routes to the same conic. Over 30 days (≈400 revolutions, n·Δt ≈ 2 500 rad) the element route's rounding of a (≈1e-16
            // relative, ×1.5 in n) and of the product is ≈ 1e-12 rad ≈ 1e-5 m; the time quantum is 1 mm. Held to 1 cm.
            double worst = 0;
            for (int day = 1; day <= 30; day++)
            {
                double dt = day * TestBodies.Day + 1234.5;
                StateVector vehicle = rails.Coast(TestBodies.Earth, Start(), Epoch, dt);
                StateVector asset = rig.Ephemeris.StateAt(record.Id, Epoch + dt);
                worst = System.Math.Max(worst, Vector3d.Distance(vehicle.Position, asset.Position));
                Assert.That(Vector3d.Distance(vehicle.Velocity, asset.Velocity), Is.LessThan(1e-5), $"day {day}");
            }

            TestContext.WriteLine($"asset vs rails over 30 days: worst position difference {worst:E2} m");
            Assert.That(worst, Is.LessThan(0.01));
        }

        [Test]
        public void The_same_record_and_time_give_the_same_bits_alone_in_a_batch_and_in_any_order()
        {
            var rig = new AssetRig();
            var records = new List<OrbitalAssetRecord>();
            rig.Recorder.Constellation(rig.Registry.Reserve(24), "satellite", TestBodies.Earth,
                EquatorialOrbit.Circular(550e3, 53 * Deg, 0.3, 0.1), ConstellationLayout.Walker(24, 4, 1), Epoch, records);
            records.Add(rig.Recorder.FromOrbit(rig.Registry.Reserve(1), "probe", TestBodies.Moon,
                new EquatorialOrbit(300e3, 100e3, 80 * Deg, new OrbitPlacement(1, 2, 3)), Epoch));
            records.Add(rig.Recorder.FromState(rig.Registry.Reserve(1), "upper-stage", TestBodies.Earth, Start(), Epoch - 5e6));

            double time = Epoch + 200 * TestBodies.Day + 0.37;
            foreach (IAssetEphemeris ephemeris in new[] { rig.Ephemeris, rig.WithJ2 })
            {
                var forward = new StateVector[records.Count];
                ephemeris.StatesAt(records, time, forward);

                // Reversed, and interleaved with the Moon's record in the middle of the Earth's.
                var shuffled = new List<OrbitalAssetRecord>(records);
                shuffled.Reverse();
                (shuffled[3], shuffled[0]) = (shuffled[0], shuffled[3]);
                var again = new StateVector[shuffled.Count + 2];
                ephemeris.StatesAt(shuffled, time, again);

                for (int i = 0; i < records.Count; i++)
                {
                    int at = shuffled.IndexOf(records[i]);
                    Assert.That(Bits(again[at]), Is.EqualTo(Bits(forward[i])), $"{records[i].Id}: order");
                    Assert.That(Bits(ephemeris.StateOf(records[i], time)), Is.EqualTo(Bits(forward[i])), $"{records[i].Id}: alone");
                }
            }
        }

        [Test]
        public void The_ground_track_of_an_equatorial_orbit_walks_east_at_the_orbit_rate_less_the_bodys_spin()
        {
            var rig = new AssetRig();

            // Circular, in the Earth's equator (tilted 23.44° in the shared axes), 700 km up: n = √(μ/r³).
            double r = TestBodies.EarthRadius + 700e3, n = System.Math.Sqrt(Mu / (r * r * r));
            OrbitalAssetRecord record = rig.Launch(EquatorialOrbit.Circular(700e3, 0, 0, 0), Epoch);

            GeodeticCoordinate first = rig.Ephemeris.SubPointAt(record.Id, Epoch);
            Assert.That(first.Latitude, Is.EqualTo(0).Within(1e-12));
            Assert.That(first.Altitude, Is.EqualTo(700e3).Within(1e-6));

            // Seen from the turning ground the satellite gains (n − 2π/sidereal day) per second: 1 000 s → 0.9903 rad east.
            const double dt = 1000.0;
            GeodeticCoordinate second = rig.Ephemeris.SubPointAt(record.Id, Epoch + dt);
            double expected = (n - MathD.TwoPi / TestBodies.EarthSiderealDay) * dt;
            Assert.That(MathD.WrapPi(second.Longitude - first.Longitude), Is.EqualTo(expected).Within(1e-9));
            Assert.That(second.Latitude, Is.EqualTo(0).Within(1e-12));

            var points = new GeodeticCoordinate[1];
            rig.Ephemeris.SubPointsAt(rig.Registry.Records, Epoch + dt, points);
            Assert.That(points[0], Is.EqualTo(second), "the batch is the single query");
        }

        static (long, long, long, long, long, long) Bits(StateVector s) => (
            System.BitConverter.DoubleToInt64Bits(s.Position.X), System.BitConverter.DoubleToInt64Bits(s.Position.Y),
            System.BitConverter.DoubleToInt64Bits(s.Position.Z), System.BitConverter.DoubleToInt64Bits(s.Velocity.X),
            System.BitConverter.DoubleToInt64Bits(s.Velocity.Y), System.BitConverter.DoubleToInt64Bits(s.Velocity.Z));

        /// <summary>
        /// The rule that makes the map's per-frame cost predictable: a batch of states or of sub-points allocates nothing, two-body or with
        /// J₂ (300 slightly eccentric records, so Kepler's equation is really solved). Its timing is the LongRun <c>AssetEphemerisCostReport</c>.
        /// </summary>
        [Test]
        public void A_batch_allocates_nothing()
        {
            var rig = new AssetRig();
            var records = new List<OrbitalAssetRecord>();
            rig.Recorder.Constellation(new OrbitalAssetId(1), "satellite", TestBodies.Earth,
                new EquatorialOrbit(600e3, 500e3, 53 * Deg, new OrbitPlacement(0, 1, 0)), new ConstellationLayout(30, 10, 0.01), Epoch, records);
            var states = new StateVector[records.Count];
            var points = new GeodeticCoordinate[records.Count];
            foreach (IAssetEphemeris ephemeris in new[] { rig.Ephemeris, rig.WithJ2 })
            {
                for (int warm = 0; warm < 2; warm++)
                {
                    ephemeris.StatesAt(records, Epoch + 1e6, states);
                    ephemeris.SubPointsAt(records, Epoch + 1e6, points);
                }

                long before = System.GC.GetAllocatedBytesForCurrentThread();
                ephemeris.StatesAt(records, Epoch + 2e6, states);
                ephemeris.SubPointsAt(records, Epoch + 2e6, points);
                Assert.That(System.GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);
            }
        }
    }
}
