using System.Collections.Generic;
using Spatium.Core.Bodies;
using Spatium.Core.Planning;
using Spatium.Core.Prediction;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Gameplay.Planning
{
    /// <summary>
    /// The planning commands on the active vehicle (<see cref="IPlanningCommands"/>) and the interaction state they leave
    /// (<see cref="IPlanningSelection"/>): each edit goes to Core's editors; selection follows adds, deletes and renumbering.
    /// </summary>
    public sealed class PlanningCommands : IPlanningCommands, IPlanningSelection
    {
        readonly IUniverseReader _universe;
        readonly IFlightPlanReader _plans;
        readonly IFlightPlanEditor _editor;
        readonly ITargetEditor _targets;
        readonly IWarpToEvent _warp;

        public PlanningCommands(IUniverseReader universe, IFlightPlanReader plans, IFlightPlanEditor editor, ITargetEditor targets, IWarpToEvent warp)
        {
            _universe = universe;
            _plans = plans;
            _editor = editor;
            _targets = targets;
            _warp = warp;
        }

        public int SelectedNodeId { get; private set; }

        public bool IsDragging { get; private set; }

        public int MovingNodeId { get; private set; }

        VehicleId Active => _universe.ActiveVehicleId;

        public bool SetTarget(BodyId body) => _targets.SetTarget(Active, PlanTarget.ForBody(body));

        public bool SetSiteTarget(BodyId body, double latitude, double longitude) =>
            _targets.SetTarget(Active, PlanTarget.ForSite(body, latitude, longitude));

        public TargetEditRefusal SiteTargetRefusal(BodyId body, double latitude, double longitude) =>
            _targets.Check(Active, PlanTarget.ForSite(body, latitude, longitude));

        public bool ClearTarget() => _targets.ClearTarget(Active);

        public bool ToggleTarget(BodyId body) =>
            _plans.TargetOf(Active) == PlanTarget.ForBody(body) ? ClearTarget() : SetTarget(body);

        public PlanEditResult AddNode(double time)
        {
            PlanEditResult result = _editor.Add(Active, time);
            if (result.Applied)
            {
                SelectedNodeId = result.NodeId;
            }

            return result;
        }

        public void SelectNode(int nodeId) => SelectedNodeId = _plans.PlanOf(Active).IndexOf(nodeId) >= 0 ? nodeId : 0;

        public void SelectAdjacentNode(int direction)
        {
            FlightPlan plan = _plans.PlanOf(Active);
            if (plan.Count == 0)
            {
                SelectedNodeId = 0;
                return;
            }

            int index = plan.IndexOf(SelectedNodeId);
            index = index < 0 ? (direction >= 0 ? 0 : plan.Count - 1) : ((index + direction) % plan.Count + plan.Count) % plan.Count;
            SelectedNodeId = plan.Nodes[index].Id;
        }

        public PlanEditResult SetComponents(int nodeId, double prograde, double normal, double radial) =>
            _editor.SetComponents(Active, nodeId, prograde, normal, radial);

        public PlanEditResult Nudge(int nodeId, double prograde, double normal, double radial)
        {
            if (!_plans.PlanOf(Active).TryGet(nodeId, out ManoeuvreNode node))
            {
                return _editor.SetComponents(Active, nodeId, prograde, normal, radial);
            }

            return _editor.SetComponents(Active, nodeId, node.Prograde + prograde, node.Normal + normal, node.Radial + radial);
        }

        public PlanEditResult MoveNode(int nodeId, double time) => _editor.Move(Active, nodeId, time);

        public PlanEditResult ShiftNode(int nodeId, double seconds)
        {
            if (!_plans.PlanOf(Active).TryGet(nodeId, out ManoeuvreNode node))
            {
                return _editor.Move(Active, nodeId, double.NaN);
            }

            return _editor.Move(Active, nodeId, node.Time + seconds);
        }

        public PlanEditResult ShiftOrbits(int nodeId, int orbits) => _editor.ShiftOrbits(Active, nodeId, orbits);

        public PlanEditResult DeleteNode(int nodeId)
        {
            PlanEditResult result = _editor.Delete(Active, nodeId);
            if (result.Applied && SelectedNodeId == nodeId)
            {
                SelectedNodeId = 0;
            }

            if (MovingNodeId == nodeId)
            {
                EndDrag();
            }

            return result;
        }

        public PlanEditResult ResetNode(int nodeId) => _editor.SetComponents(Active, nodeId, 0.0, 0.0, 0.0);

        public void BeginDrag() => IsDragging = true;

        public void EndDrag()
        {
            IsDragging = false;
            MovingNodeId = 0;
        }

        public void BeginMove(int nodeId)
        {
            MovingNodeId = nodeId;
            IsDragging = true;
        }

        public bool WarpToNextEvent() => _warp.Engage();
    }
}
