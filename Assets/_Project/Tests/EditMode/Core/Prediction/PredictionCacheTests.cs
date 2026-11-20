using System;
using System.Collections.Generic;
using System.Diagnostics;
using NUnit.Framework;
using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Orbits;
using Spatium.Core.Prediction;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Core.Prediction
{
    /// <summary>
    /// Brief §H: the prefix cache gives the same answer as a cold prediction (while a node is dragged, and while the vehicle
    /// coasts along its first conic), allocates nothing once warm, and its cost on the free-return plan is reported.
    /// </summary>
    public sealed class PredictionCacheTests
    {
        const double Mu = TestBodies.EarthMu;
        const double Node = 600.0;
        const double FreeReturnDeltaV = 3_158.74;
        static readonly double FreeReturnLead = 132.829 * MathD.DegreesToRadians;

        PlanningRig _rig;
        StateVector _start;

        [SetUp]
        public void SetUp()
        {
            // 200 km LEO, timed so that at the node the Moon leads by the free-return φ (brief §C).
            _rig = new PlanningRig(PlanarTestBodies.CreateCatalog());
            double r = TestTrajectories.ParkingRadius, n = System.Math.Sqrt(Mu / (r * r * r));
            Vector3d moon = _rig.Ephemeris.StateRelativeToParent(PlanarTestBodies.Moon, Node).Position;
            double angle = System.Math.Atan2(moon.Y, moon.X) - FreeReturnLead - n * Node;
            var u = new Vector3d(System.Math.Cos(angle), System.Math.Sin(angle), 0);
            _start = new StateVector(u * r, Vector3d.Cross(Vector3d.UnitZ, u) * System.Math.Sqrt(Mu / r));
        }

        PredictionRequest Request(double time, StateVector state, PredictionPrecision precision) =>
            new PredictionRequest(PlanarTestBodies.Earth, state, time, 4, 30 * 86400.0, PlanarTestBodies.Moon, precision);

        static ManoeuvreNode[] Plan(double deltaV, double secondTime = 4.0 * 86400.0) => new[]
        {
            new ManoeuvreNode(1, Node, PlanarTestBodies.Earth, deltaV, 0, 0),
            new ManoeuvreNode(2, secondTime, BodyId.None, 0.5, 0, 0),
        };

        [Test]
        public void The_free_return_plan_predicts_Earth_Moon_Earth()
        {
            var prediction = new TrajectoryPrediction();
            _rig.Predictor.Predict(Request(0, _start, PredictionPrecision.Fine), Plan(FreeReturnDeltaV, 20 * 86400.0), prediction);
            IReadOnlyList<TrajectoryPatch> p = prediction.Patches;
            Assert.That(p.Count, Is.EqualTo(4));
            Assert.That(p[0].End, Is.EqualTo(TrajectoryPatchEnd.Manoeuvre));
            Assert.That(p[1].Kind, Is.EqualTo(TrajectoryPatchKind.Encounter));
            Assert.That(p[1].IsPlanned, Is.True);
            Assert.That(p[2].Body, Is.EqualTo(PlanarTestBodies.Moon));
            Assert.That(p[3].Body, Is.EqualTo(PlanarTestBodies.Earth));
        }

        [Test]
        public void Dragging_a_node_reuses_the_prefix_and_matches_a_cold_prediction()
        {
            var cached = new TrajectoryPrediction();
            _rig.Predictor.Predict(Request(0, _start, PredictionPrecision.Fine), Plan(FreeReturnDeltaV), cached);

            ManoeuvreNode[] dragged = Plan(FreeReturnDeltaV + 0.37);
            _rig.Predictor.Predict(Request(0, _start, PredictionPrecision.Fine), dragged, cached);
            Assert.That(cached.ReusedPatches, Is.EqualTo(1), "the LEO patch up to the dragged node");
            AssertSame(cached, Cold(Request(0, _start, PredictionPrecision.Fine), dragged), 0.0);

            // Moving the second node keeps everything up to the first.
            ManoeuvreNode[] moved = Plan(FreeReturnDeltaV + 0.37, 4.5 * 86400.0);
            _rig.Predictor.Predict(Request(0, _start, PredictionPrecision.Fine), moved, cached);
            Assert.That(cached.ReusedPatches, Is.EqualTo(3), "LEO, transfer and lunar patches end before the second node");
            AssertSame(cached, Cold(Request(0, _start, PredictionPrecision.Fine), moved), 0.0);
        }

        [Test]
        public void Coasting_along_the_first_conic_reuses_the_path_and_matches_a_cold_prediction()
        {
            var cached = new TrajectoryPrediction();
            ManoeuvreNode[] plan = Plan(FreeReturnDeltaV);
            _rig.Predictor.Predict(Request(0, _start, PredictionPrecision.Fine), plan, cached);

            const double later = 250.0;
            StateVector moved = _rig.OrbitMath.Propagate(_start, Mu, later);
            _rig.Predictor.Predict(Request(later, moved, PredictionPrecision.Fine), plan, cached);
            Assert.That(cached.ReusedPatches, Is.GreaterThanOrEqualTo(1));
            Assert.That(cached.Patches[0].StartTime, Is.EqualTo(later));
            AssertSame(cached, Cold(Request(later, moved, PredictionPrecision.Fine), plan), 1e-6);
        }

        [Test]
        public void Prediction_cost_report_cold_and_dragging()
        {
            // Brief §G H (perf, non-gating): reported, asserted only against a generous ceiling. Dragging must not allocate.
            ManoeuvreNode[] plan = Plan(FreeReturnDeltaV, 20 * 86400.0);
            const int coldRuns = 40, dragRuns = 400;
            var watch = Stopwatch.StartNew();
            for (int i = 0; i < coldRuns; i++)
            {
                Cold(Request(0, _start, PredictionPrecision.Fine), plan);
            }

            double cold = watch.Elapsed.TotalMilliseconds / coldRuns;

            var buffer = new TrajectoryPrediction();
            var drag = (ManoeuvreNode[])plan.Clone();
            for (int i = 0; i < 40; i++)
            {
                drag[0] = drag[0].WithComponents(FreeReturnDeltaV + 0.01 * (i % 20), 0, 0);
                _rig.Predictor.Predict(Request(0, _start, PredictionPrecision.Dragging), drag, buffer);
            }

            long allocated = GC.GetAllocatedBytesForCurrentThread();
            watch.Restart();
            for (int i = 0; i < dragRuns; i++)
            {
                drag[0] = drag[0].WithComponents(FreeReturnDeltaV + 0.01 * (i % 20), 0, 0);
                _rig.Predictor.Predict(Request(0, _start, PredictionPrecision.Dragging), drag, buffer);
            }

            double dragging = watch.Elapsed.TotalMilliseconds / dragRuns;
            allocated = GC.GetAllocatedBytesForCurrentThread() - allocated;
            TestContext.WriteLine($"prediction cost (free return, 4 patches, CA to the Moon): cold {cold:F3} ms, dragging {dragging:F3} ms, " +
                $"{buffer.Patches.Count} patches, {buffer.Events.Count} events, allocated while dragging {allocated} B");

            Assert.That(cold, Is.LessThan(50.0), "generous ceiling (brief §H estimate 0.4–1.2 ms)");
            Assert.That(dragging, Is.LessThan(50.0));
            Assert.That(allocated, Is.Zero, "allocation-free once warm (brief §H c)");
        }

        TrajectoryPrediction Cold(in PredictionRequest request, IReadOnlyList<ManoeuvreNode> nodes)
        {
            var prediction = new TrajectoryPrediction();
            _rig.Predictor.Predict(request, nodes, prediction);
            return prediction;
        }

        static void AssertSame(TrajectoryPrediction actual, TrajectoryPrediction expected, double tolerance)
        {
            Assert.That(actual.Patches.Count, Is.EqualTo(expected.Patches.Count), "patches");
            for (int i = 0; i < expected.Patches.Count; i++)
            {
                TrajectoryPatch a = actual.Patches[i], e = expected.Patches[i];
                Assert.That(a.Body, Is.EqualTo(e.Body));
                Assert.That(a.End, Is.EqualTo(e.End));
                Assert.That(a.Kind, Is.EqualTo(e.Kind));
                Assert.That(a.AfterNode, Is.EqualTo(e.AfterNode));
                Assert.That(a.StartTime, Is.EqualTo(e.StartTime).Within(tolerance));
                Assert.That(a.EndTime, Is.EqualTo(e.EndTime).Within(tolerance));
                Assert.That(Vector3d.Distance(a.EndState.Position, e.EndState.Position), Is.LessThanOrEqualTo(tolerance * 1e4 + 1e-6), $"patch {i} end");
            }

            Assert.That(actual.Events.Count, Is.EqualTo(expected.Events.Count), "events");
            for (int i = 0; i < expected.Events.Count; i++)
            {
                Assert.That(actual.Events[i].Kind, Is.EqualTo(expected.Events[i].Kind), $"event {i}");
                Assert.That(actual.Events[i].Time, Is.EqualTo(expected.Events[i].Time).Within(tolerance + 1e-6), $"event {i} time");
                Assert.That(actual.Events[i].PatchIndex, Is.EqualTo(expected.Events[i].PatchIndex));
            }

            for (int k = 0; k < expected.Nodes.Count; k++)
            {
                Assert.That(actual.PatchAfterNode(k), Is.EqualTo(expected.PatchAfterNode(k)), $"node {k}");
            }
        }
    }
}
