using Spatium.Core.Prediction;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Planning
{
    /// <summary>The reference <see cref="INodeStateClassifier"/> (the rule order is stated on the interface).</summary>
    public sealed class NodeStateClassifier : INodeStateClassifier
    {
        readonly INodeExecutionStatus _execution;
        readonly PlanningSettings _settings;

        public NodeStateClassifier(INodeExecutionStatus execution, PlanningSettings settings)
        {
            _execution = execution;
            _settings = settings;
        }

        public ManoeuvreNodeState Classify(VehicleId vehicle, FlightPlan plan, int nodeIndex, TrajectoryPrediction planPrediction, double now, double ignitionLead)
        {
            ManoeuvreNode node = plan.Nodes[nodeIndex];
            switch (_execution.PhaseOf(vehicle, node.Id))
            {
                case NodeExecutionPhase.Burning:
                    return ManoeuvreNodeState.Burning;
                case NodeExecutionPhase.Done:
                    return ManoeuvreNodeState.Done;
            }

            if (node.Time < now)
            {
                return ManoeuvreNodeState.Missed;
            }

            if (!Reaches(planPrediction, node))
            {
                return ManoeuvreNodeState.Invalid;
            }

            for (int i = 0; i < nodeIndex; i++)
            {
                ManoeuvreNode earlier = plan.Nodes[i];
                if (earlier.Time >= now && _execution.PhaseOf(vehicle, earlier.Id) != NodeExecutionPhase.Done)
                {
                    return ManoeuvreNodeState.Planned;
                }
            }

            double lead = ignitionLead > 0 ? ignitionLead : 0.0;
            return now >= node.Time - lead - _settings.ImminentWindow ? ManoeuvreNodeState.Imminent : ManoeuvreNodeState.Next;
        }

        /// <summary>The prediction applies the node (matched by id, then time: the prediction's node list may be a subset).</summary>
        static bool Reaches(TrajectoryPrediction prediction, in ManoeuvreNode node)
        {
            if (prediction == null)
            {
                return true;
            }

            for (int i = 0; i < prediction.Nodes.Count; i++)
            {
                ManoeuvreNode predicted = prediction.Nodes[i];
                if (predicted.Id == node.Id && predicted.Time.Equals(node.Time))
                {
                    return prediction.ReachesNode(i);
                }
            }

            return false;
        }
    }
}
