using Spatium.Core.Bodies;
using Spatium.Core.Orbits;

namespace Spatium.Core.Gravity
{
    /// <summary>The moment a trajectory changes reference body, and its state re-expressed in the new body's BCI frame.</summary>
    public readonly struct ReferenceChange
    {
        /// <summary>Simulation time of the change, s since J2000.</summary>
        public readonly double Time;

        /// <summary>The new reference body.</summary>
        public readonly BodyId NewBody;

        /// <summary>The state at <see cref="Time"/> in <see cref="NewBody"/>'s BCI frame (continuous with the old one).</summary>
        public readonly StateVector StateInNewFrame;

        public ReferenceChange(double time, BodyId newBody, StateVector stateInNewFrame)
        {
            Time = time;
            NewBody = newBody;
            StateInNewFrame = stateInNewFrame;
        }

        public override string ToString() => $"→ {NewBody} at {Time:R}: {StateInNewFrame}";
    }
}
