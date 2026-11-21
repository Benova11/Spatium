using System.Diagnostics;
using NUnit.Framework;
using Spatium.Core.Bodies;
using Spatium.Core.Flight;
using Spatium.Core.Math;
using Spatium.Core.Orbits;
using Spatium.Core.Planning;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;
using Spatium.Tests.EditMode.Core;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Sim
{
    /// <summary>
    /// S4 T11 item 8 (perf, non-gating; LongRun): the cost of DESCENT's PDI prediction on LV-9's lander in the 100 × 15 km lunar orbit,
    /// from apolune (PDI half an orbit ahead): the first, whole-orbit scan (DESCENT's first ARMED step), a refresh from the last
    /// prediction's neighbourhood (every <see cref="DescentTimings.PdiRefresh"/>), and the no-site ground-track pick. Reported; held only to
    /// a generous ceiling. Measured (Debug, .NET 6): the whole-orbit scan at 2 s was 11.5 ms; with the 20 s coarse pass 1.2 ms, the
    /// refresh 0.2 ms, the track pick 0.3 ms — the same PDI to the bisection's resolution (the landing LongRun unchanged).
    /// </summary>
    [Category("LongRun")]
    public sealed class PdiPredictionCostReport
    {
        static readonly BodyId Moon = TestBodies.Moon;

        [SetUp]
        public void OnlyWhenRequested() => LongRunGate.RequireRequest();

        [Test]
        public void PDI_prediction_cost_report()
        {
            PartCatalog catalog = TestLv9.Catalog();
            TestSimulation sim = TestSimulation.OverTerrain(TestSimulation.FlatGround(), catalog);
            double mu = TestBodies.MoonMu, radius = TestBodies.MoonRadius;
            double ra = radius + 100e3, rp = radius + 15e3;
            double va = System.Math.Sqrt(mu * 2 * rp / (ra * (ra + rp)));
            VehicleState vehicle = sim.Factory.Create(TestLv9.LanderStack(catalog),
                new VehiclePlacement(Moon, new StateVector(new Vector3d(ra, 0, 0), new Vector3d(0, va, 0)), QuaternionD.Identity, Vector3d.Zero, Situation.Flying));
            sim.Input(vehicle, 0, AttitudeMode.StabilityAssist, Vector3d.UnitZ, 1);
            sim.Steps(1);
            IVehicleReader reader = sim.Reader(vehicle);
            double now = sim.Universe.Time;

            // The site a braking arc past perilune (180° + 16° from here), on the orbit's ground track.
            GeodeticCoordinate site = sim.Frames.ToGeodetic(Moon, new Vector3d(-System.Math.Cos(0.28), -System.Math.Sin(0.28), 0) * radius, now + 3600.0);
            var memory = new DescentMemory { Phase = ProgramPhase.DescentArmed, Body = Moon, SiteLatitude = site.Latitude, SiteLongitude = site.Longitude };
            memory.Downrange = sim.DescentGeometry.ApproachDirection(reader.State, in memory, now);

            sim.Pdi.Predict(reader, in memory, now, 0.0); // JIT
            var watch = Stopwatch.StartNew();
            double pdi = sim.Pdi.Predict(reader, in memory, now, 0.0);
            double first = watch.Elapsed.TotalMilliseconds;

            double from = System.Math.Max(0.0, pdi - now - sim.DescentSettings.Timings.ActiveLead);
            watch.Restart();
            double again = sim.Pdi.Predict(reader, in memory, now, from);
            double refresh = watch.Elapsed.TotalMilliseconds;

            sim.Pdi.SiteOnTrack(reader, now);
            watch.Restart();
            sim.Pdi.SiteOnTrack(reader, now);
            double track = watch.Elapsed.TotalMilliseconds;

            TestContext.WriteLine($"PDI in {pdi - now:F1} s (refresh: {again - now:F1} s); first prediction (whole orbit) {first:F1} ms, refresh {refresh:F1} ms, " +
                                  $"site on track {track:F1} ms");
            Assert.That(double.IsNaN(pdi), Is.False, "a PDI was found");
            Assert.That(again, Is.EqualTo(pdi).Within(1e-3), "the refresh finds the same PDI");
            Assert.That(first, Is.LessThan(2000.0), "generous ceiling");
        }
    }
}
