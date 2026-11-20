using Spatium.Core.Prediction;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Planning
{
    /// <summary>
    /// A node's UX §3.5 state, in this order: the execution hook's BURNING/DONE (<see cref="INodeExecutionStatus"/>); MISSED
    /// when its time is before now; INVALID when <paramref name="planPrediction"/> (the plan's path) does not reach it; for
    /// the earliest future node IMMINENT within its ignition lead + <see cref="PlanningSettings.ImminentWindow"/> of ignition,
    /// else NEXT; otherwise PLANNED.
    /// </summary>
    public interface INodeStateClassifier
    {
        /// <summary>
        /// The state of node <paramref name="nodeIndex"/> of <paramref name="plan"/> at <paramref name="now"/>, given its
        /// <paramref name="ignitionLead"/> (s, <see cref="BurnEstimate.IgnitionLead"/>) and the prediction of the plan.
        /// </summary>
        ManoeuvreNodeState Classify(VehicleId vehicle, FlightPlan plan, int nodeIndex, TrajectoryPrediction planPrediction, double now, double ignitionLead);
    }
}
