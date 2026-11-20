using Spatium.Core.Bodies;

namespace Spatium.Core.Planning
{
    /// <summary>The next event on the active vehicle's path (UX §12 <c>warp.next_event</c>), an immutable value.</summary>
    public readonly struct NextEvent
    {
        public NextEvent(NextEventKind kind, double eventTime, double arrivalTime, BodyId body, int nodeId)
        {
            Kind = kind;
            EventTime = eventTime;
            ArrivalTime = arrivalTime;
            Body = body;
            NodeId = nodeId;
        }

        public NextEventKind Kind { get; }

        /// <summary>When the event happens (for a node: its ignition, t_n − t½), s since J2000.</summary>
        public double EventTime { get; }

        /// <summary>
        /// Where warp should arrive at ×1: <see cref="EventTime"/> less the safe lead (<see cref="PlanningSettings.WarpArrivalLead"/>;
        /// none for a reference change, which the rails stop at exactly), never before now. s since J2000.
        /// </summary>
        public double ArrivalTime { get; }

        /// <summary>The body concerned: the new body at a reference change, else the patch's body.</summary>
        public BodyId Body { get; }

        /// <summary>The node's id for <see cref="NextEventKind.NodeIgnition"/>; 0 otherwise.</summary>
        public int NodeId { get; }
    }
}
