using Spatium.Core.Bodies;
using Spatium.Core.Planning;
using Spatium.Core.Prediction;
using Spatium.Gameplay.Session;

namespace Spatium.Gameplay.Planning
{
    /// <summary>
    /// The return as the plan flies it (UX return-and-entry §7.1–§7.3, §17 <c>entry_pred.*</c>): the entry the plan makes after the selected
    /// node (the node panel's RESULT rows and corridor gauge), the same before a drag began (the gauge's hollow diamond), and the entry the
    /// plan makes anywhere (the map's EI and splash markers). Core's <see cref="IEntryPredictor"/> on the planning read model's predictions,
    /// re-run only when a prediction or the selection changes.
    /// </summary>
    public interface IReturnPlanModel
    {
        /// <summary>The entry after the selected node (<see cref="EntryPrediction.HasEntry"/> false: none, or no node selected).</summary>
        EntryPrediction NodeEntry { get; }

        /// <summary>The selected node's time, s (the RESULT's "Return … from TEI").</summary>
        double NodeTime { get; }

        /// <summary>γ at the interface before the drag in progress, rad; NaN when nothing is being dragged.</summary>
        double WasFlightPathAngle { get; }

        /// <summary>The entry on the whole plan (the map's markers).</summary>
        EntryPrediction PlanEntry { get; }

        /// <summary>The corridor of the body <paramref name="entry"/> enters (<see cref="EntryCorridor.None"/> without one).</summary>
        EntryCorridor CorridorOf(EntryPrediction entry);

        /// <summary>The body's display name.</summary>
        string BodyName(EntryPrediction entry);
    }

    /// <inheritdoc cref="IReturnPlanModel"/>
    public sealed class ReturnPlanModel : IReturnPlanModel, IFramePresenter
    {
        readonly IPlanningReadModel _planning;
        readonly IEntryPredictor _predictor;
        readonly IBodyCatalog _bodies;
        readonly EntryPrediction _was = new EntryPrediction();
        int _version = -1, _selected = -2;
        bool _moving;

        public ReturnPlanModel(IPlanningReadModel planning, IEntryPredictor predictor, IBodyCatalog bodies)
        {
            _planning = planning;
            _predictor = predictor;
            _bodies = bodies;
        }

        public EntryPrediction NodeEntry { get; } = new EntryPrediction();
        public EntryPrediction PlanEntry { get; } = new EntryPrediction();
        public double NodeTime { get; private set; } = double.NaN;
        public double WasFlightPathAngle => _moving && _was.HasEntry ? _was.FlightPathAngle : double.NaN;

        public EntryCorridor CorridorOf(EntryPrediction entry) => entry.HasEntry ? _bodies.Get(entry.Body).Atmosphere.Entry : EntryCorridor.None;

        public string BodyName(EntryPrediction entry) => entry.HasEntry ? _bodies.Get(entry.Body).Name : string.Empty;

        public void Present(float frameSeconds)
        {
            if (!_planning.HasTrajectory)
            {
                NodeEntry.Clear();
                PlanEntry.Clear();
                NodeTime = double.NaN;
                _version = -1;
                _selected = -2;
                return;
            }

            int selected = _planning.SelectedIndex;
            if (_planning.PredictionVersion == _version && selected == _selected)
            {
                return;
            }

            _version = _planning.PredictionVersion;
            _selected = selected;
            TrajectoryPrediction plan = _planning.Plan;
            _predictor.Predict(plan, PlanEntry);
            NodeEntry.Clear();
            NodeTime = double.NaN;
            if (selected >= 0 && selected < _planning.Nodes.Count)
            {
                NodeTime = _planning.Nodes[selected].Time;
                int patch = plan.PatchAfterNode(selected);
                if (patch >= 0)
                {
                    _predictor.Predict(plan, patch, plan.Patches.Count, NodeEntry);
                }
            }

            // The drag's starting point: the move base (the plan without the node being moved) keeps the entry before the move.
            bool moving = _planning.HasMoveBase;
            if (moving && !_moving)
            {
                _predictor.Predict(_planning.MoveBase, _was);
            }

            _moving = moving;
        }
    }
}
