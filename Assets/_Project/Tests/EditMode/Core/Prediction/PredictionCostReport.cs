using System.Diagnostics;
using NUnit.Framework;
using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Orbits;
using Spatium.Core.Prediction;
using Spatium.Tests.EditMode.Core.Support;
using Spatium.Tests.EditMode.Sim;

namespace Spatium.Tests.EditMode.Core.Prediction
{
    /// <summary>
    /// Brief §H (perf, non-gating): the predictor's cost on the free-return plan, cold and while a node is dragged, reported and
    /// held only to a generous ceiling. LongRun: <c>tools/sim/core-test.sh --filter "TestCategory=LongRun"</c>, or in Unity on
    /// request. The allocation rule it used to carry is <see cref="PredictionCacheTests"/>' essential test.
    /// </summary>
    [Category("LongRun")]
    public sealed class PredictionCostReport
    {
        const double Mu = TestBodies.EarthMu;
        const double Node = 600.0;
        const double FreeReturnDeltaV = 3_158.74;
        static readonly double FreeReturnLead = 132.829 * MathD.DegreesToRadians;

        [SetUp]
        public void OnlyWhenRequested() => LongRunGate.RequireRequest();

        [Test]
        public void Prediction_cost_report_cold_and_dragging()
        {
            var rig = new PlanningRig(PlanarTestBodies.CreateCatalog());
            double r = TestTrajectories.ParkingRadius, n = System.Math.Sqrt(Mu / (r * r * r));
            Vector3d moon = rig.Ephemeris.StateRelativeToParent(PlanarTestBodies.Moon, Node).Position;
            double angle = System.Math.Atan2(moon.Y, moon.X) - FreeReturnLead - n * Node;
            var u = new Vector3d(System.Math.Cos(angle), System.Math.Sin(angle), 0);
            var start = new StateVector(u * r, Vector3d.Cross(Vector3d.UnitZ, u) * System.Math.Sqrt(Mu / r));
            ManoeuvreNode[] plan =
            {
                new ManoeuvreNode(1, Node, PlanarTestBodies.Earth, FreeReturnDeltaV, 0, 0),
                new ManoeuvreNode(2, 20 * 86400.0, BodyId.None, 0.5, 0, 0),
            };

            const int coldRuns = 40, dragRuns = 400;
            var watch = Stopwatch.StartNew();
            for (int i = 0; i < coldRuns; i++)
            {
                rig.Predictor.Predict(Request(start, PredictionPrecision.Fine), plan, new TrajectoryPrediction());
            }

            double cold = watch.Elapsed.TotalMilliseconds / coldRuns;

            var buffer = new TrajectoryPrediction();
            var drag = (ManoeuvreNode[])plan.Clone();
            for (int i = 0; i < 40 + dragRuns; i++)
            {
                if (i == 40)
                {
                    watch.Restart();
                }

                drag[0] = drag[0].WithComponents(FreeReturnDeltaV + 0.01 * (i % 20), 0, 0);
                rig.Predictor.Predict(Request(start, PredictionPrecision.Dragging), drag, buffer);
            }

            double dragging = watch.Elapsed.TotalMilliseconds / dragRuns;
            TestContext.WriteLine($"prediction cost (free return, 4 patches, CA to the Moon): cold {cold:F3} ms, dragging {dragging:F3} ms, " +
                $"{buffer.Patches.Count} patches, {buffer.Events.Count} events");
            Assert.That(cold, Is.LessThan(50.0), "generous ceiling (brief §H estimate 0.4–1.2 ms)");
            Assert.That(dragging, Is.LessThan(50.0));
        }

        static PredictionRequest Request(StateVector state, PredictionPrecision precision) =>
            new PredictionRequest(PlanarTestBodies.Earth, state, 0, 4, 30 * 86400.0, PlanarTestBodies.Moon, precision);
    }
}
