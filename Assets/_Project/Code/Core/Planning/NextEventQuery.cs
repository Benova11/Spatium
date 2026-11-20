using System.Collections.Generic;
using Spatium.Core.Bodies;
using Spatium.Core.Prediction;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Planning
{
    /// <summary>
    /// The reference <see cref="INextEventQuery"/>: predicts the vehicle through its plan (the default patch limit, the longest
    /// horizon) into its own prediction — the cache keeps this cheap while the vehicle coasts along an unchanged path — and
    /// takes the earliest event ahead: a node's ignition (its time less the half-Δv lead on the current stages, earlier nodes'
    /// Δv spent first), a reference change, a periapsis or an impact.
    /// </summary>
    public sealed class NextEventQuery : INextEventQuery
    {
        readonly UniverseState _universe;
        readonly ITrajectoryPredictor _predictor;
        readonly INodeBurnCalculator _burns;
        readonly IBodyCatalog _catalog;
        readonly PlanningSettings _planning;
        readonly PredictionSettings _prediction;
        readonly TrajectoryPrediction _path = new TrajectoryPrediction();
        readonly BurnStageSegment[] _segments = System.Array.Empty<BurnStageSegment>();

        public NextEventQuery(
            UniverseState universe,
            ITrajectoryPredictor predictor,
            INodeBurnCalculator burns,
            IBodyCatalog catalog,
            PlanningSettings planning,
            PredictionSettings prediction)
        {
            _universe = universe;
            _predictor = predictor;
            _burns = burns;
            _catalog = catalog;
            _planning = planning;
            _prediction = prediction;
        }

        public bool TryGetNext(VehicleId vehicle, out NextEvent next)
        {
            next = default;
            if (!_universe.TryGetVehicle(vehicle, out VehicleState state) ||
                (state.Situation != Situation.Flying && state.Situation != Situation.Coasting))
            {
                return false;
            }

            double now = _universe.Time;
            IReadOnlyList<ManoeuvreNode> nodes = (state.FlightPlan ?? FlightPlan.Empty).Nodes;
            var request = new PredictionRequest(state.ReferenceBody, state.State, now, _prediction.DefaultPatchLimit, _prediction.MaxHorizon,
                BodyId.None, PredictionPrecision.Fine);
            _predictor.Predict(request, nodes, _path);

            bool found = false;
            IReadOnlyList<TrajectoryEvent> events = _path.Events;
            for (int i = 0; i < events.Count; i++)
            {
                TrajectoryEvent e = events[i];
                NextEvent candidate;
                switch (e.Kind)
                {
                    case TrajectoryEventKind.Node:
                        candidate = Ignition(vehicle, nodes, e, now);
                        break;
                    case TrajectoryEventKind.ReferenceChange:
                        candidate = new NextEvent(NextEventKind.ReferenceChange, e.Time, e.Time, e.Body, 0);
                        break;
                    case TrajectoryEventKind.Periapsis:
                        candidate = Led(NextEventKind.Periapsis, e, now);
                        break;
                    case TrajectoryEventKind.Impact:
                        candidate = Led(NextEventKind.Impact, e, now);
                        break;
                    default:
                        continue;
                }

                if (candidate.EventTime > now && (!found || candidate.EventTime < next.EventTime))
                {
                    next = candidate;
                    found = true;
                }
            }

            return found;
        }

        NextEvent Led(NextEventKind kind, in TrajectoryEvent e, double now) =>
            new NextEvent(kind, e.Time, System.Math.Max(now, e.Time - _planning.WarpArrivalLead), e.Body, 0);

        NextEvent Ignition(VehicleId vehicle, IReadOnlyList<ManoeuvreNode> nodes, in TrajectoryEvent e, double now)
        {
            ManoeuvreNode node = _path.Nodes[e.NodeIndex];
            double mu = _catalog.Get(e.Body).GravitationalParameter;
            var anchor = new ManoeuvreAnchor(node.Time, e.Body, e.State, ManoeuvreBasis.At(e.State), mu, e.PatchIndex);
            BurnConditions conditions = BurnConditions.At(in anchor).With(1.0, double.PositiveInfinity, PlanBurns.DeltaVBefore(nodes, e.NodeIndex, now));
            BurnEstimate estimate = _burns.Estimate(vehicle, node.DeltaVMagnitude, in conditions, _segments);
            double ignition = node.Time - estimate.IgnitionLead;
            return new NextEvent(NextEventKind.NodeIgnition, ignition, System.Math.Max(now, ignition - _planning.WarpArrivalLead), e.Body, node.Id);
        }
    }
}
