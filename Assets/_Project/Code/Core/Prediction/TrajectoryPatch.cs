using Spatium.Core.Bodies;
using Spatium.Core.Orbits;

namespace Spatium.Core.Prediction
{
    /// <summary>One conic arc of a predicted trajectory about one body (an immutable value).</summary>
    public readonly struct TrajectoryPatch
    {
        public TrajectoryPatch(
            BodyId body,
            double startTime,
            double endTime,
            StateVector startState,
            StateVector endState,
            OrbitalElements elements,
            TrajectoryPatchEnd end,
            TrajectoryPatchKind kind,
            BodyId nextBody,
            int afterNode)
        {
            Body = body;
            StartTime = startTime;
            EndTime = endTime;
            StartState = startState;
            EndState = endState;
            Elements = elements;
            End = end;
            Kind = kind;
            NextBody = nextBody;
            AfterNode = afterNode;
        }

        /// <summary>The reference body; states are in its BCI frame.</summary>
        public BodyId Body { get; }

        /// <summary>Start, s since J2000.</summary>
        public double StartTime { get; }

        /// <summary>End, s since J2000.</summary>
        public double EndTime { get; }

        /// <summary>The state at <see cref="StartTime"/> (after any manoeuvre that opened the patch).</summary>
        public StateVector StartState { get; }

        /// <summary>The state at <see cref="EndTime"/>, in this patch's frame (before any manoeuvre that closes it).</summary>
        public StateVector EndState { get; }

        /// <summary>
        /// The conic's elements, <b>osculating at <see cref="StartTime"/></b> (their epoch). Under patched conics they hold for the
        /// whole patch; under an n-body model they are only the start's osculating conic (ADR-0013's "osculating" role, brief §C).
        /// </summary>
        public OrbitalElements Elements { get; }

        /// <summary>How the patch ends.</summary>
        public TrajectoryPatchEnd End { get; }

        /// <summary>What the patch is (shape, or how it ends when that decides it).</summary>
        public TrajectoryPatchKind Kind { get; }

        /// <summary>The body the next patch is about when <see cref="End"/> is <see cref="TrajectoryPatchEnd.ReferenceChange"/>; else <see cref="BodyId.None"/>.</summary>
        public BodyId NextBody { get; }

        /// <summary>
        /// Index (into the node list given to the predictor) of the latest manoeuvre applied at or before this patch's start;
        /// −1 when the patch is on the current, unplanned path.
        /// </summary>
        public int AfterNode { get; }

        /// <summary>True when the patch lies after a manoeuvre node (drawn as the planned path).</summary>
        public bool IsPlanned => AfterNode >= 0;

        /// <summary><see cref="EndTime"/> − <see cref="StartTime"/>, s.</summary>
        public double Duration => EndTime - StartTime;
    }
}
