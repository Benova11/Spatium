using System.Collections.Generic;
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
using UnityEngine;

namespace Spatium.Tests.EditMode.Gameplay.Planning
{
    /// <summary>
    /// The planning read model (Sprint 4 T5) against fakes over Core's reference planning services: it re-predicts only when its
    /// inputs change (not every frame for a coasting vehicle), predicts at dragging precision while a handle is held, maps
    /// Core's node results to the right node (post-burn apoapsis against vis-viva), and raises the plan's shortfall.
    /// </summary>
    public sealed class PlanningReadModelTests
    {
        const double T0 = 1.0e7;
        const float Frame = 1f / 60f;

        PlanningRig _rig;
        CountingPredictor _predictor;
        FakeBurns _burns;
        FakeSelection _selection;
        FakeSensed _sensed;
        PlanningSettingsAsset _settings;
        PlanningReadModel _model;
        VehicleState _vehicle;

        [SetUp]
        public void SetUp()
        {
            _rig = new PlanningRig(TestBodies.CreateCatalog());
            double r = TestTrajectories.ParkingRadius;
            _vehicle = _rig.Place(TestBodies.Earth, new StateVector(new Vector3d(r, 0, 0), new Vector3d(0, System.Math.Sqrt(TestBodies.EarthMu / r), 0)), T0);
            _predictor = new CountingPredictor(_rig.Predictor);
            _burns = new FakeBurns();
            _selection = new FakeSelection();
            _sensed = new FakeSensed();
            _settings = ScriptableObject.CreateInstance<PlanningSettingsAsset>();
            var universe = new UniverseReader(_rig.Universe, new MassPropertiesCalculator(new PartCatalog(new PartDefinition[0])));
            var prediction = new PlanningPredictionServices(_predictor, _rig.Reader, _rig.Anchoring, _rig.Encounters, new NoNextEvent(), _rig.Catalog, _rig.Ephemeris);
            var execution = new NullNodeExecutionStatus();
            var burns = new PlanningBurnServices(_burns, new NodeStateClassifier(execution, _rig.Planning), _rig.TargetReadouts, execution,
                _sensed);
            _model = new PlanningReadModel(universe, prediction, burns, _selection, _settings, PredictionSettings.Default);
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_settings);

        [Test]
        public void A_coasting_vehicle_is_predicted_once_until_its_plan_or_target_changes()
        {
            _model.Present(Frame);
            Assert.That(_predictor.Calls, Is.EqualTo(2), "the plan and the current path");
            for (int i = 0; i < 30; i++)
            {
                _model.Present(Frame);
            }

            Assert.That(_predictor.Calls, Is.EqualTo(2), "nothing changed: the cached predictions stand");

            _rig.Editor.Add(_vehicle.Id, T0 + 600.0);
            _model.Present(Frame);
            Assert.That(_predictor.Calls, Is.EqualTo(4), "a plan edit (new revision) re-predicts once");
            _model.Present(Frame);
            Assert.That(_predictor.Calls, Is.EqualTo(4));

            _rig.Targets.SetTarget(_vehicle.Id, PlanTarget.ForBody(TestBodies.Moon));
            _model.Present(Frame);
            Assert.That(_predictor.Calls, Is.EqualTo(6), "a new target re-predicts once");
            Assert.That(_predictor.LastTarget, Is.EqualTo(TestBodies.Moon), "closest approaches against the target");
        }

        [Test]
        public void A_held_handle_predicts_at_dragging_precision_and_the_release_once_more_finely()
        {
            _model.Present(Frame);
            Assert.That(_predictor.LastPrecision, Is.EqualTo(PredictionPrecision.Fine));

            _selection.IsDragging = true;
            _model.Present(Frame);
            Assert.That(_predictor.LastPrecision, Is.EqualTo(PredictionPrecision.Dragging));
            int calls = _predictor.Calls;

            _selection.IsDragging = false;
            _model.Present(Frame);
            Assert.That(_predictor.Calls, Is.EqualTo(calls + 2), "the release re-predicts");
            Assert.That(_predictor.LastPrecision, Is.EqualTo(PredictionPrecision.Fine));
        }

        [Test]
        public void Node_rows_carry_Core_results_for_their_own_node_and_the_plan_shortfall()
        {
            // Two prograde burns on a 200 km circular orbit: 100 m/s at +600 s, then 40 m/s at +5000 s (after the first apoapsis).
            int first = _rig.Editor.Add(_vehicle.Id, T0 + 600.0).NodeId;
            _rig.Editor.SetComponents(_vehicle.Id, first, 100.0, 0.0, 0.0);
            int second = _rig.Editor.Add(_vehicle.Id, T0 + 5000.0).NodeId;
            _rig.Editor.SetComponents(_vehicle.Id, second, 40.0, 0.0, 0.0);
            _burns.Available = 120.0;

            _model.Present(Frame);

            Assert.That(_model.Nodes.Count, Is.EqualTo(2));
            PlanningNodeReadout one = _model.Nodes[0];
            Assert.That(one.Id, Is.EqualTo(first));
            Assert.That(one.HasAnchor, Is.True);

            // Vis-viva: v = v_c + 100 at r, apoapsis r_a = 2a − r, a = 1 / (2/r − v²/μ).
            double r = TestTrajectories.ParkingRadius;
            double v = System.Math.Sqrt(TestBodies.EarthMu / r) + 100.0;
            double a = 1.0 / (2.0 / r - v * v / TestBodies.EarthMu);
            Assert.That(one.Result.ApoapsisAltitude, Is.EqualTo(2.0 * a - r - TestBodies.EarthRadius).Within(1.0), "post-burn apoapsis, m");
            Assert.That(one.Result.PeriapsisAltitude, Is.EqualTo(r - TestBodies.EarthRadius).Within(1.0), "the burn point stays the periapsis");
            Assert.That(Vector3d.Dot(one.InertialDeltaV.Normalized, one.Anchor.State.Velocity.Normalized), Is.EqualTo(1.0).Within(1e-9),
                "a prograde node's inertial vector is along the pre-burn velocity");

            // Each node's burn arithmetic is Core's estimate for its own Δv, with the earlier node's Δv spent first.
            Assert.That(_burns.Requests, Is.EqualTo(new List<(double, double)> { (100.0, 0.0), (40.0, 100.0) }));
            Assert.That(one.Burn.DeltaV, Is.EqualTo(100.0));
            Assert.That(_model.Nodes[1].Burn.DeltaV, Is.EqualTo(40.0));

            // The plan needs 140 m/s against 120 available: 20 m/s short (UX §4.4 caution).
            Assert.That(_model.DeltaVAvailable, Is.EqualTo(120.0));
            Assert.That(_model.Shortfall, Is.EqualTo(20.0).Within(1e-9));
            Assert.That(_model.Burn.HasNode && _model.Burn.NodeId == first, Is.True, "the burn read-out flies the next node");
        }

        [Test]
        public void Anchors_read_off_the_plan_match_Core_anchoring_node_for_node()
        {
            // Three burns, the later ones on the patches the earlier ones leave (each node ends its patch: the boundary case).
            int[] ids =
            {
                _rig.Editor.Add(_vehicle.Id, T0 + 600.0).NodeId,
                _rig.Editor.Add(_vehicle.Id, T0 + 3000.0).NodeId,
                _rig.Editor.Add(_vehicle.Id, T0 + 3001.0).NodeId, // one separation on (S4 T4: an add closer is refused)
            };
            _rig.Editor.SetComponents(_vehicle.Id, ids[0], 300.0, 20.0, -10.0);
            _rig.Editor.SetComponents(_vehicle.Id, ids[1], -50.0, 0.0, 30.0);
            _rig.Editor.SetComponents(_vehicle.Id, ids[2], 5.0, 5.0, 0.0);
            _model.Present(Frame);

            FlightPlan plan = _rig.Reader.PlanOf(_vehicle.Id);
            Assert.That(_model.Nodes.Count, Is.EqualTo(3));
            for (int i = 0; i < 3; i++)
            {
                PlanningNodeReadout node = _model.Nodes[i];
                Assert.That(_rig.Anchoring.TryAnchor(_vehicle.Id, plan, node.Time, PredictionPrecision.Fine, out ManoeuvreAnchor core), Is.True);
                Assert.That(node.HasAnchor, Is.True, $"node {i + 1}");
                Assert.That(node.Anchor.Body, Is.EqualTo(core.Body));
                Assert.That(node.Anchor.PatchIndex, Is.EqualTo(core.PatchIndex), $"node {i + 1} patch");
                Assert.That(Vector3d.Distance(node.Anchor.State.Position, core.State.Position), Is.LessThan(1e-3), $"node {i + 1} position, m");
                Assert.That(Vector3d.Distance(node.Anchor.State.Velocity, core.State.Velocity), Is.LessThan(1e-6), $"node {i + 1} velocity, m/s");
            }
        }

        [Test]
        public void Remaining_delta_v_counts_only_what_was_sensed_since_the_nodes_ignition()
        {
            // 100 m/s prograde at +600 s; the fake burn's ignition lead is 50 s, so ignition comes at +550 s.
            int id = _rig.Editor.Add(_vehicle.Id, T0 + 600.0).NodeId;
            _rig.Editor.SetComponents(_vehicle.Id, id, 100.0, 0.0, 0.0);
            _sensed.Value = new Vector3d(0, 7, 0);
            _model.Present(Frame);
            Assert.That(_model.Burn.HasNode && _model.Burn.NodeId == id, Is.True);
            Assert.That(_model.Burn.DeltaVRemaining, Is.EqualTo(100.0).Within(1e-9), "before ignition: the planned Δv (the ascent's sensed Δv is not this burn's)");
            Assert.That(_model.Burn.IsSensed, Is.False);

            Vector3d along = _model.Nodes[0].InertialDeltaV.Normalized;
            _rig.Universe.Restore(T0 + 551.0, 0, 0.02);
            _model.Present(Frame);
            Assert.That(_model.Burn.IsSensed, Is.True, "ignition time: the baseline is taken");
            Assert.That(_model.Burn.DeltaVRemaining, Is.EqualTo(100.0).Within(1e-9));

            _sensed.Value += along * 40.0;
            _model.Present(Frame);
            Assert.That(_model.Burn.DeltaVRemaining, Is.EqualTo(60.0).Within(1e-6), "40 m/s along the node's vector leaves 60");
        }

        sealed class FakeSensed : ISensedDeltaVSource
        {
            public Vector3d Value;

            public bool TryGetSensedDeltaV(VehicleId vehicle, out Vector3d sensed)
            {
                sensed = Value;
                return true;
            }
        }

        sealed class CountingPredictor : ITrajectoryPredictor
        {
            readonly ITrajectoryPredictor _inner;

            public CountingPredictor(ITrajectoryPredictor inner) => _inner = inner;

            public int Calls { get; private set; }
            public PredictionPrecision LastPrecision { get; private set; }
            public BodyId LastTarget { get; private set; }

            public void Predict(in PredictionRequest request, IReadOnlyList<ManoeuvreNode> nodes, TrajectoryPrediction into)
            {
                Calls++;
                LastPrecision = request.Precision;
                LastTarget = request.Target;
                _inner.Predict(in request, nodes, into);
            }

            public void Predict(BodyId referenceBody, StateVector state, double time, int maxPatches, double horizon, TrajectoryPrediction into) =>
                _inner.Predict(referenceBody, state, time, maxPatches, horizon, into);
        }

        sealed class FakeBurns : INodeBurnCalculator
        {
            public double Available = 1e4;
            public readonly List<(double, double)> Requests = new List<(double, double)>();

            public BurnEstimate Estimate(VehicleId vehicle, double deltaV, in BurnConditions conditions, BurnStageSegment[] segments)
            {
                Requests.Add((deltaV, conditions.DeltaVBefore));
                return new BurnEstimate(deltaV, System.Math.Max(0.0, Available - conditions.DeltaVBefore), 100.0, 50.0, 0.0, 0.0, 0, -1, false);
            }

            public BurnEstimate Estimate(StageSummary[] stages, int stageCount, double deltaV, in BurnConditions conditions, BurnStageSegment[] segments) =>
                Estimate(default, deltaV, in conditions, segments);
        }

        sealed class FakeSelection : IPlanningSelection
        {
            public int SelectedNodeId { get; set; }
            public bool IsDragging { get; set; }
            public int MovingNodeId { get; set; }
        }

        sealed class NoNextEvent : INextEventQuery
        {
            public bool TryGetNext(VehicleId vehicle, out NextEvent next)
            {
                next = default;
                return false;
            }
        }
    }
}
