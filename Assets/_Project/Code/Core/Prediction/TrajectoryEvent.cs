using Spatium.Core.Bodies;
using Spatium.Core.Orbits;

namespace Spatium.Core.Prediction
{
    /// <summary>
    /// One event on a predicted trajectory (brief §C: <c>TrajectoryEvent {Kind, Time, Body, Distance, StateInBodyFrame}</c>), an
    /// immutable value. Events are listed in time order in <see cref="TrajectoryPrediction.Events"/>.
    /// </summary>
    public readonly struct TrajectoryEvent
    {
        public TrajectoryEvent(TrajectoryEventKind kind, double time, BodyId body, BodyId otherBody, double distance, StateVector state, int patchIndex, int nodeIndex)
        {
            Kind = kind;
            Time = time;
            Body = body;
            OtherBody = otherBody;
            Distance = distance;
            State = state;
            PatchIndex = patchIndex;
            NodeIndex = nodeIndex;
        }

        /// <summary>What happens.</summary>
        public TrajectoryEventKind Kind { get; }

        /// <summary>When, s since J2000.</summary>
        public double Time { get; }

        /// <summary>
        /// The body the event is about, whose BCI frame <see cref="State"/> is in: the new body for
        /// <see cref="TrajectoryEventKind.ReferenceChange"/>, the target for <see cref="TrajectoryEventKind.ClosestApproach"/>,
        /// otherwise the patch's body.
        /// </summary>
        public BodyId Body { get; }

        /// <summary>The body left at a <see cref="TrajectoryEventKind.ReferenceChange"/>; <see cref="BodyId.None"/> otherwise.</summary>
        public BodyId OtherBody { get; }

        /// <summary>The vehicle's distance from <see cref="Body"/>'s centre at <see cref="Time"/>, m (= |State.Position|).</summary>
        public double Distance { get; }

        /// <summary>The vehicle's state relative to <see cref="Body"/> at <see cref="Time"/> (BCI; before the burn for a node).</summary>
        public StateVector State { get; }

        /// <summary>The patch the event lies on (for a reference change: the patch it ends).</summary>
        public int PatchIndex { get; }

        /// <summary>For <see cref="TrajectoryEventKind.Node"/>: the node's index in the request's node list; −1 otherwise.</summary>
        public int NodeIndex { get; }
    }
}
