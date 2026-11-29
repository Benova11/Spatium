using System;
using System.Collections.Generic;
using System.Diagnostics;
using NUnit.Framework;
using Spatium.Core.Bodies;
using Spatium.Core.OrbitalAssets;
using Spatium.Core.Orbits;

namespace Spatium.Tests.EditMode.Core.OrbitalAssets
{
    /// <summary>
    /// The cost of placing every asset once (the map does it each frame): one batch call for 300 and for 3 000 records, two-body and
    /// with J₂, and one coverage evaluation. The time is <b>reported</b>, never asserted; the rule that is asserted is the one that
    /// makes the cost predictable: a batch allocates nothing. LongRun (perf, non-gating: its warm-ups cost over a second, so it is out
    /// of the fast suite; <c>AssetEphemerisTests</c> and <c>AssetCoverageTests</c> hold the allocation rule there).
    /// Read it with <c>tools/sim/core-test.sh --filter "FullyQualifiedName~AssetEphemerisCostReport" --logger "console;verbosity=detailed"</c>.
    /// </summary>
    [Category("LongRun")]
    public sealed class AssetEphemerisCostReport
    {
        const double Epoch = TestBodies.GameEpoch;

        [SetUp]
        public void OnlyWhenRequested() => Spatium.Tests.EditMode.Sim.LongRunGate.RequireRequest();

        [Test]
        public void One_batch_of_300_and_of_3000_records_allocates_nothing_and_reports_its_time()
        {
            var rig = new AssetRig();
            foreach (int count in new[] { 300, 3000 })
            {
                // Shells of 30 planes, slightly eccentric so Kepler's equation is really solved.
                var records = new List<OrbitalAssetRecord>();
                rig.Recorder.Constellation(new OrbitalAssetId(1), "satellite", TestBodies.Earth,
                    new EquatorialOrbit(600e3, 500e3, 53 * AssetRig.Deg, new OrbitPlacement(0, 1, 0)), new ConstellationLayout(30, count / 30, 0.01), Epoch, records);
                var states = new StateVector[count];
                var points = new GeodeticCoordinate[count];

                double twoBody = Time(() => rig.Ephemeris.StatesAt(records, Epoch + 1e6, states));
                double withJ2 = Time(() => rig.WithJ2.StatesAt(records, Epoch + 1e6, states));
                double subPoints = Time(() => rig.Ephemeris.SubPointsAt(records, Epoch + 1e6, points));
                TestContext.WriteLine($"asset ephemeris, {count} records, one batch: two-body {twoBody * 1000:F1} µs ({twoBody * 1e6 / count:F0} ns each), " +
                    $"J2 secular {withJ2 * 1000:F1} µs ({withJ2 * 1e6 / count:F0} ns each), sub-points {subPoints * 1000:F1} µs");

                foreach (IAssetEphemeris ephemeris in new[] { rig.Ephemeris, rig.WithJ2 })
                {
                    long before = GC.GetAllocatedBytesForCurrentThread();
                    ephemeris.StatesAt(records, Epoch + 2e6, states);
                    ephemeris.SubPointsAt(records, Epoch + 2e6, points);
                    Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero, $"{count} records: a batch allocates nothing");
                }
            }

            // The constellation screen: 30 satellites against a 10° grid of 648 ground points.
            var shell = new List<OrbitalAssetRecord>();
            rig.Recorder.Constellation(new OrbitalAssetId(1), "satellite", TestBodies.Earth, EquatorialOrbit.Circular(550e3, 53 * AssetRig.Deg, 0, 0),
                ConstellationLayout.Walker(30, 5, 1), Epoch, shell);
            var grid = new List<GeodeticCoordinate>();
            for (int lat = -85; lat <= 85; lat += 10)
            {
                for (int lon = -175; lon <= 175; lon += 10)
                {
                    grid.Add(new GeodeticCoordinate(lat * AssetRig.Deg, lon * AssetRig.Deg, 0));
                }
            }

            var scratch = new StateVector[shell.Count];
            double fraction = 0;
            double coverage = Time(() => fraction = rig.Coverage.CoveredFraction(TestBodies.Earth, shell, grid, 25 * AssetRig.Deg, Epoch + 1e6, scratch));
            TestContext.WriteLine($"coverage, {shell.Count} satellites × {grid.Count} ground points: {coverage * 1000:F1} µs (fraction {fraction:F3})");
        }

        /// <summary>The best of several timed runs of <paramref name="call"/>, ms per call, after a quarter-second warm-up (the JIT's optimised tier).</summary>
        static double Time(Action call)
        {
            var warm = Stopwatch.StartNew();
            while (warm.ElapsedMilliseconds < 250)
            {
                call();
            }

            double best = double.MaxValue;
            for (int run = 0; run < 7; run++)
            {
                const int calls = 40;
                var watch = Stopwatch.StartNew();
                for (int i = 0; i < calls; i++)
                {
                    call();
                }

                best = System.Math.Min(best, watch.Elapsed.TotalMilliseconds / calls);
            }

            return best;
        }
    }
}
