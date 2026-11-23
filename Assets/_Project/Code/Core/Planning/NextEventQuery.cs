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
        readonly IUniverseReader _universe;
        readonly IFlightPlanReader _plans;
        readonly ITrajectoryPredictor _predictor;
        readonly INodeBurnTiming _timing;
        readonly INodeEngageTiming _engage;
        readonly PlanningSettings _planning;
        readonly PredictionSettings _prediction;
        readonly TrajectoryPrediction _path = new TrajectoryPrediction();

        public NextEventQuery(
            IUniverseReader universe,
            IFlightPlanReader plans,
            ITrajectoryPredictor predictor,
            INodeBurnTiming timing,
            INodeEngageTiming engage,
            PlanningSettings planning,
            PredictionSettings prediction)
        {
            _universe = universe;
            _plans = plans;
            _predictor = predictor;
            _timing = timing;
            _engage = engage;
            _planning = planning;
            _prediction = prediction;
        }

        public bool TryGetNext(VehicleId vehicle, out NextEvent next)
        {
            next = default;
            if (!_universe.TryGetVehicle(vehicle, out IVehicleReader state) ||
                (state.Situation != Situation.Flying && state.Situation != Situation.Coasting))
            {
                return false;
            }

            double now = _universe.Time;
            IReadOnlyList<ManoeuvreNode> nodes = _plans.PlanOf(vehicle).Nodes;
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
                        candidate = Ignition(vehicle, e, now, state.Program.Active != Flight.FlightProgramId.Execute);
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

        /// <summary>
        /// The node's ignition (<see cref="INodeBurnTiming"/>, the one home): arrival at its warp stop, never before now — or, while EXEC
        /// is not engaged and its engage-by (<see cref="INodeEngageTiming"/>) is still ahead, arrival at the engage-by (UX return-and-entry §4).
        /// </summary>
        NextEvent Ignition(VehicleId vehicle, in TrajectoryEvent e, double now, bool execIdle)
        {
            ManoeuvreNode node = _path.Nodes[e.NodeIndex];
            if (execIdle)
            {
                NodeEngage engage = _engage.Engage(vehicle, e.NodeIndex);
                if (engage.Known && engage.EngageBy > now && engage.EngageBy < engage.Ignition - _planning.WarpArrivalLead)
                {
                    // Arrive a lead before the deadline, as at an ignition: landing on it would leave no time to press G.
                    return new NextEvent(NextEventKind.EngageBy, engage.EngageBy, System.Math.Max(now, engage.EngageBy - _planning.WarpArrivalLead), e.Body, node.Id);
                }
            }

            double ignition = _timing.IgnitionTime(vehicle, e.NodeIndex);
            double stop = _timing.StopTime(vehicle, e.NodeIndex, now);
            return new NextEvent(NextEventKind.NodeIgnition, ignition, double.IsNaN(stop) ? now : System.Math.Max(now, System.Math.Min(stop, ignition - _planning.WarpArrivalLead)),
                e.Body, node.Id);
        }
    }
}
