using System.Collections.Generic;
using System.Diagnostics;
using NUnit.Framework;
using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Orbits;
using Spatium.Core.Planning;
using Spatium.Core.Prediction;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Planning;
using Spatium.Tests.EditMode.Core;
using Spatium.Tests.EditMode.Core.Support;
using Spatium.Tests.EditMode.Sim;
using UnityEngine;

namespace Spatium.Tests.EditMode.Gameplay.Planning
{
    /// <summary>
    /// The cost of one drag frame on the map (review finding 4; planning UX §3.3 "within 100 ms"), reported, not gating: the free
    /// return from LEO (TLI node + a later trim, the Moon targeted), dragged two ways — a gizmo handle (Core's
    /// <c>SetComponents</c>, then the read model's frame) and the TLI node moved in time (Core's <c>Move</c>, then the frame) —
    /// with the predictions and anchors each frame runs counted. LongRun: <c>tools/sim/run-mission.sh</c>-style request only.
    /// </summary>
    [Category("LongRun")]
    public sealed class PlanningDragCostReport
    {
        const double Node = 600.0;
        const double FreeReturnDeltaV = 3_158.74;
        const int Warm = 20, Frames = 200;
        static readonly double FreeReturnLead = 132.829 * MathD.DegreesToRadians;

        [SetUp]
        public void OnlyWhenRequested() => LongRunGate.RequireRequest();

        [Test]
        public void Drag_frame_cost_report()
        {
            var rig = new PlanningRig(PlanarTestBodies.CreateCatalog());
            double mu = rig.Mu(PlanarTestBodies.Earth), r = TestTrajectories.ParkingRadius, n = System.Math.Sqrt(mu / (r * r * r));
            Vector3d moon = rig.Ephemeris.StateRelativeToParent(PlanarTestBodies.Moon, Node).Position;
            double angle = System.Math.Atan2(moon.Y, moon.X) - FreeReturnLead - n * Node;
            var u = new Vector3d(System.Math.Cos(angle), System.Math.Sin(angle), 0);
            VehicleState vehicle = rig.Place(PlanarTestBodies.Earth, new StateVector(u * r, Vector3d.Cross(Vector3d.UnitZ, u) * System.Math.Sqrt(mu / r)), 0.0);
            int tli = rig.Editor.Add(vehicle.Id, Node).NodeId;
            rig.Editor.SetComponents(vehicle.Id, tli, FreeReturnDeltaV, 0, 0);
            int trim = rig.Editor.Add(vehicle.Id, 4 * 86400.0).NodeId;
            rig.Editor.SetComponents(vehicle.Id, trim, 0.5, 0, 0);
            rig.Targets.SetTarget(vehicle.Id, PlanTarget.ForBody(PlanarTestBodies.Moon));

            var predictor = new CountingPredictor(rig.Predictor);
            var anchoring = new CountingAnchoring(rig.Anchoring);
            var selection = new Selection();
            var settings = ScriptableObject.CreateInstance<PlanningSettingsAsset>();
            try
            {
                var universe = new UniverseReader(rig.Universe, new MassPropertiesCalculator(new PartCatalog(new PartDefinition[0])));
                var prediction = new PlanningPredictionServices(predictor, rig.Reader, anchoring, rig.Encounters, new NextEventQuery(universe, rig.Reader, predictor,
                    new NodeBurnTiming(universe, rig.Reader, new FlatBurns(), rig.Planning, double.PositiveInfinity), NullNodeEngageTiming.Instance, rig.Planning, rig.Settings),
                    rig.Catalog, rig.Ephemeris);
                var execution = new NullNodeExecutionStatus();
                var burns = new PlanningBurnServices(new FlatBurns(), new NodeStateClassifier(execution, rig.Planning), rig.TargetReadouts, execution, NullNodeEngageTiming.Instance);
                var model = new PlanningReadModel(universe, prediction, burns, selection, settings, rig.Settings);
                model.Present(1f / 60f);
                Assert.That(model.PlanEncounter.Kind, Is.Not.EqualTo(EncounterKind.None), "the plan reaches the Moon");

                selection.IsDragging = true;
                Measure("handle drag (SetComponents + frame)", i =>
                {
                    rig.Editor.SetComponents(vehicle.Id, tli, FreeReturnDeltaV + 0.01 * (i % 20), 0, 0);
                    model.Present(1f / 60f);
                }, predictor, anchoring);

                selection.MovingNodeId = tli;
                Measure("node move (Move + frame)", i =>
                {
                    rig.Editor.Move(vehicle.Id, tli, Node + 0.5 * (i % 20));
                    model.Present(1f / 60f);
                }, predictor, anchoring);
            }
            finally
            {
                Object.DestroyImmediate(settings);
            }
        }

        static void Measure(string name, System.Action<int> frame, CountingPredictor predictor, CountingAnchoring anchoring)
        {
            for (int i = 0; i < Warm; i++)
            {
                frame(i);
            }

            predictor.Calls = anchoring.Calls = 0;
            var watch = Stopwatch.StartNew();
            for (int i = 0; i < Frames; i++)
            {
                frame(Warm + i);
            }

            double ms = watch.Elapsed.TotalMilliseconds / Frames;
            TestContext.WriteLine($"drag frame, {name}: {ms:F3} ms per frame, read-model predictions {predictor.Calls / (double)Frames:F2} and anchors " +
                                  $"{anchoring.Calls / (double)Frames:F2} per frame (Core's editor anchors not counted)");
            UnityEngine.Debug.Log($"[drag-cost] {name}: {ms:F3} ms/frame, predictions {predictor.Calls / (double)Frames:F2}/frame, anchors {anchoring.Calls / (double)Frames:F2}/frame");
            Assert.That(ms, Is.LessThan(100.0), "planning UX §3.3: a drag step lands within 100 ms");
        }

        sealed class Selection : IPlanningSelection
        {
            public int SelectedNodeId { get; set; }
            public bool IsDragging { get; set; }
            public int MovingNodeId { get; set; }
        }

        sealed class CountingPredictor : ITrajectoryPredictor
        {
            readonly ITrajectoryPredictor _inner;

            public CountingPredictor(ITrajectoryPredictor inner) => _inner = inner;

            public int Calls { get; set; }

            public void Predict(in PredictionRequest request, IReadOnlyList<ManoeuvreNode> nodes, TrajectoryPrediction into)
            {
                Calls++;
                _inner.Predict(in request, nodes, into);
            }

            public void Predict(BodyId referenceBody, StateVector state, double time, int maxPatches, double horizon, TrajectoryPrediction into)
            {
                Calls++;
                _inner.Predict(referenceBody, state, time, maxPatches, horizon, into);
            }
        }

        sealed class CountingAnchoring : IManoeuvreAnchoring
        {
            readonly IManoeuvreAnchoring _inner;

            public CountingAnchoring(IManoeuvreAnchoring inner) => _inner = inner;

            public int Calls { get; set; }

            public bool TryAnchor(VehicleId vehicle, FlightPlan plan, double time, PredictionPrecision precision, out ManoeuvreAnchor anchor)
            {
                Calls++;
                return _inner.TryAnchor(vehicle, plan, time, precision, out anchor);
            }
        }

        sealed class FlatBurns : INodeBurnCalculator
        {
            public BurnEstimate Estimate(VehicleId vehicle, double deltaV, in BurnConditions conditions, BurnStageSegment[] segments) =>
                new BurnEstimate(deltaV, 1e4, 100.0, 50.0, 0.0, 0.0, 0, -1, false);

            public BurnEstimate Estimate(StageSummary[] stages, int stageCount, double deltaV, in BurnConditions conditions, BurnStageSegment[] segments) =>
                Estimate(default, deltaV, in conditions, segments);
        }
    }
}
