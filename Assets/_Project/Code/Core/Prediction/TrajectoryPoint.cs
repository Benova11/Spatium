using Spatium.Core.Bodies;
using Spatium.Core.Orbits;

namespace Spatium.Core.Prediction
{
    /// <summary>The vehicle on a predicted trajectory at one instant (an immutable value), for hover cards, ghosts and node anchors.</summary>
    public readonly struct TrajectoryPoint
    {
        public TrajectoryPoint(int patchIndex, double time, BodyId body, StateVector state, BodyId frameBody, StateVector stateInFrame)
        {
            PatchIndex = patchIndex;
            Time = time;
            Body = body;
            State = state;
            FrameBody = frameBody;
            StateInFrame = stateInFrame;
        }

        /// <summary>The patch the instant lies on.</summary>
        public int PatchIndex { get; }

        /// <summary>The instant, s since J2000.</summary>
        public double Time { get; }

        /// <summary>The patch's body.</summary>
        public BodyId Body { get; }

        /// <summary>The state relative to <see cref="Body"/> (BCI).</summary>
        public StateVector State { get; }

        /// <summary>The frame asked for (the map's draw frame).</summary>
        public BodyId FrameBody { get; }

        /// <summary>The same state relative to <see cref="FrameBody"/> at <see cref="Time"/> (BCI).</summary>
        public StateVector StateInFrame { get; }
    }
}
