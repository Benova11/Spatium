using Spatium.Core.Bodies;
using Spatium.Core.Orbits;

namespace Spatium.Core.Gravity
{
    /// <summary>A change of reference body: when it happens, the new body, and the state re-expressed in its frame.</summary>
    public readonly struct ReferenceChange
    {
        public readonly double Time;
        public readonly BodyId NewBody;
        public readonly StateVector StateInNewFrame;

        public ReferenceChange(double time, BodyId newBody, StateVector stateInNewFrame)
        {
            Time = time;
            NewBody = newBody;
            StateInNewFrame = stateInNewFrame;
        }
    }
}
