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
            TrajectoryPatchEnd end)
        {
            Body = body;
            StartTime = startTime;
            EndTime = endTime;
            StartState = startState;
            EndState = endState;
            Elements = elements;
            End = end;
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

        /// <summary>The conic's elements, epoch <see cref="StartTime"/>.</summary>
        public OrbitalElements Elements { get; }

        /// <summary>How the patch ends.</summary>
        public TrajectoryPatchEnd End { get; }

        /// <summary><see cref="EndTime"/> − <see cref="StartTime"/>, s.</summary>
        public double Duration => EndTime - StartTime;
    }
}
