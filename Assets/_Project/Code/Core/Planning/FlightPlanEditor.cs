using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Prediction;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Planning
{
    /// <summary>
    /// The reference <see cref="IFlightPlanEditor"/>: each command builds the new immutable <see cref="FlightPlan"/> and writes
    /// it to <c>VehicleState.FlightPlan</c>. Anchors come from <see cref="IManoeuvreAnchoring"/> against the plan without the
    /// node being edited; moves anchor at <see cref="PredictionPrecision.Dragging"/> (they come once per frame while dragging),
    /// adds at fine precision. Re-anchoring keeps the inertial Δv: components are its projections on the new basis (brief §B).
    /// </summary>
    public sealed class FlightPlanEditor : IFlightPlanEditor
    {
        readonly UniverseState _universe;
        readonly IManoeuvreAnchoring _anchoring;
        readonly PlanningSettings _settings;

        public FlightPlanEditor(UniverseState universe, IManoeuvreAnchoring anchoring, PlanningSettings settings)
        {
            _universe = universe;
            _anchoring = anchoring;
            _settings = settings;
        }

        public PlanEditResult Add(VehicleId vehicle, double time)
        {
            if (!_universe.TryGetVehicle(vehicle, out VehicleState state))
            {
                return PlanEditResult.Refused(PlanEditOutcome.NoVehicle, 0, 0);
            }

            FlightPlan plan = PlanOf(state);
            if (double.IsNaN(time) || double.IsInfinity(time))
            {
                return PlanEditResult.Refused(PlanEditOutcome.Invalid, 0, plan.Revision);
            }

            if (time < _universe.Time)
            {
                return PlanEditResult.Refused(PlanEditOutcome.InPast, 0, plan.Revision);
            }

            for (int i = 0; i < plan.Count; i++)
            {
                if (System.Math.Abs(plan.Nodes[i].Time - time) < _settings.MinimumNodeSeparation)
                {
                    return PlanEditResult.Refused(PlanEditOutcome.TooClose, plan.Nodes[i].Id, plan.Revision);
                }
            }

            if (!_anchoring.TryAnchor(vehicle, plan, time, PredictionPrecision.Fine, out ManoeuvreAnchor anchor))
            {
                return PlanEditResult.Refused(NoAnchor(state), 0, plan.Revision);
            }

            FlightPlan edited = plan.WithAdded(new ManoeuvreNode(0, time, anchor.Body, 0.0, 0.0, 0.0), out int id);
            state.FlightPlan = edited;
            return new PlanEditResult(PlanEditOutcome.Applied, id, time, false, false, edited.Revision);
        }

        public PlanEditResult SetComponents(VehicleId vehicle, int nodeId, double prograde, double normal, double radial)
        {
            if (!TryFind(vehicle, nodeId, out VehicleState state, out FlightPlan plan, out ManoeuvreNode node, out PlanEditResult refusal))
            {
                return refusal;
            }

            if (!Finite(prograde) || !Finite(normal) || !Finite(radial))
            {
                return PlanEditResult.Refused(PlanEditOutcome.Invalid, nodeId, plan.Revision);
            }

            FlightPlan edited = plan.WithReplaced(node.WithComponents(prograde, normal, radial));
            state.FlightPlan = edited;
            return new PlanEditResult(PlanEditOutcome.Applied, nodeId, node.Time, false, false, edited.Revision);
        }

        public PlanEditResult Move(VehicleId vehicle, int nodeId, double time)
        {
            if (!TryFind(vehicle, nodeId, out VehicleState state, out FlightPlan plan, out ManoeuvreNode node, out PlanEditResult refusal))
            {
                return refusal;
            }

            if (!Finite(time))
            {
                return PlanEditResult.Refused(PlanEditOutcome.Invalid, nodeId, plan.Revision);
            }

            // Between the present (or the previous node) and the next node, a separation apart.
            int index = plan.IndexOf(nodeId);
            double low = _universe.Time;
            if (index > 0)
            {
                low = System.Math.Max(low, plan.Nodes[index - 1].Time + _settings.MinimumNodeSeparation);
            }

            double high = index + 1 < plan.Count ? plan.Nodes[index + 1].Time - _settings.MinimumNodeSeparation : double.PositiveInfinity;
            if (low > high)
            {
                return PlanEditResult.Refused(PlanEditOutcome.NoRoom, nodeId, plan.Revision);
            }

            double target = MathD.Clamp(time, low, high);
            bool clamped = !target.Equals(time);

            FlightPlan others = plan.WithRemoved(nodeId);
            if (!_anchoring.TryAnchor(vehicle, others, target, PredictionPrecision.Dragging, out ManoeuvreAnchor anchor))
            {
                return PlanEditResult.Refused(NoAnchor(state), nodeId, plan.Revision);
            }

            ManoeuvreNode moved = Reanchor(vehicle, others, node, target, in anchor, out bool reanchored);
            FlightPlan edited = plan.WithReplaced(moved);
            state.FlightPlan = edited;
            return new PlanEditResult(PlanEditOutcome.Applied, nodeId, target, clamped, reanchored, edited.Revision);
        }

        public PlanEditResult ShiftOrbits(VehicleId vehicle, int nodeId, int orbits)
        {
            if (!TryFind(vehicle, nodeId, out VehicleState state, out FlightPlan plan, out ManoeuvreNode node, out PlanEditResult refusal))
            {
                return refusal;
            }

            if (!_anchoring.TryAnchor(vehicle, plan.WithRemoved(nodeId), System.Math.Max(node.Time, _universe.Time), PredictionPrecision.Fine, out ManoeuvreAnchor anchor))
            {
                return PlanEditResult.Refused(NoAnchor(state), nodeId, plan.Revision);
            }

            double period = anchor.Period;
            if (double.IsInfinity(period))
            {
                return PlanEditResult.Refused(PlanEditOutcome.OpenPath, nodeId, plan.Revision);
            }

            return Move(vehicle, nodeId, node.Time + orbits * period);
        }

        public PlanEditResult Delete(VehicleId vehicle, int nodeId)
        {
            if (!TryFind(vehicle, nodeId, out VehicleState state, out FlightPlan plan, out ManoeuvreNode node, out PlanEditResult refusal))
            {
                return refusal;
            }

            FlightPlan edited = plan.WithRemoved(nodeId);
            state.FlightPlan = edited;
            return new PlanEditResult(PlanEditOutcome.Applied, nodeId, node.Time, false, false, edited.Revision);
        }

        public PlanEditResult Clear(VehicleId vehicle)
        {
            if (!_universe.TryGetVehicle(vehicle, out VehicleState state))
            {
                return PlanEditResult.Refused(PlanEditOutcome.NoVehicle, 0, 0);
            }

            FlightPlan edited = PlanOf(state).Cleared();
            state.FlightPlan = edited;
            return new PlanEditResult(PlanEditOutcome.Applied, 0, double.NaN, false, false, edited.Revision);
        }

        /// <summary>
        /// <paramref name="node"/> at <paramref name="time"/> on <paramref name="anchor"/>. In another body's patch the inertial
        /// Δv (in the old basis, at the old time) is re-expressed in the new basis; otherwise the components are kept.
        /// </summary>
        ManoeuvreNode Reanchor(VehicleId vehicle, FlightPlan others, in ManoeuvreNode node, double time, in ManoeuvreAnchor anchor, out bool reanchored)
        {
            reanchored = false;
            BodyId oldFrame = node.FrameBody;
            if (oldFrame.IsNone || oldFrame == anchor.Body)
            {
                return node.WithAnchor(time, anchor.Body, node.Prograde, node.Normal, node.Radial);
            }

            if (node.DeltaVMagnitude == 0 ||
                !_anchoring.TryAnchor(vehicle, others, node.Time, PredictionPrecision.Dragging, out ManoeuvreAnchor previous) ||
                previous.Body != oldFrame)
            {
                return node.WithAnchor(time, anchor.Body, node.Prograde, node.Normal, node.Radial);
            }

            Vector3d deltaV = node.DeltaVIn(previous.Basis);
            ManoeuvreBasis basis = anchor.Basis;
            reanchored = true;
            return node.WithAnchor(time, anchor.Body,
                Vector3d.Dot(deltaV, basis.Prograde), Vector3d.Dot(deltaV, basis.Normal), Vector3d.Dot(deltaV, basis.Radial));
        }

        bool TryFind(VehicleId vehicle, int nodeId, out VehicleState state, out FlightPlan plan, out ManoeuvreNode node, out PlanEditResult refusal)
        {
            node = default;
            plan = FlightPlan.Empty;
            if (!_universe.TryGetVehicle(vehicle, out state))
            {
                refusal = PlanEditResult.Refused(PlanEditOutcome.NoVehicle, nodeId, 0);
                return false;
            }

            plan = PlanOf(state);
            if (!plan.TryGet(nodeId, out node))
            {
                refusal = PlanEditResult.Refused(PlanEditOutcome.NoNode, nodeId, plan.Revision);
                return false;
            }

            // The rule for edits during a burn (S4 review finding 13): refused while EXEC is burning that node (UX §3.5 BURNING).
            if (state.Program.Active == Flight.FlightProgramId.Execute && state.Program.Execution.NodeId == nodeId
                && Flight.BurnRemaining.IsIgnited(state.Program.Execution))
            {
                refusal = PlanEditResult.Refused(PlanEditOutcome.Burning, nodeId, plan.Revision);
                return false;
            }

            refusal = default;
            return true;
        }

        PlanEditOutcome NoAnchor(VehicleState state) =>
            state.Situation == Situation.Flying || state.Situation == Situation.Coasting ? PlanEditOutcome.BeyondPath : PlanEditOutcome.NoTrajectory;

        static FlightPlan PlanOf(VehicleState state) => state.FlightPlan ?? FlightPlan.Empty;

        static bool Finite(double value) => !double.IsNaN(value) && !double.IsInfinity(value);
    }
}
