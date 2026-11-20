using Spatium.Core.Bodies;
using Spatium.Core.Orbits;

namespace Spatium.Core.Planning
{
    /// <summary>
    /// The target read-out (UX §2.2, §12 "Target") for a state: distance; when the target orbits the vehicle's reference
    /// body, the relative inclination (angle between the orbit normals), the phase angle, the times to the relative
    /// ascending/descending nodes (where the vehicle's orbit crosses the target's plane, along ĥ_v × ĥ_t) and the plane-change
    /// Δv at each. Pure; frames: BCI of <paramref name="referenceBody"/>.
    /// </summary>
    public interface ITargetReadoutCalculator
    {
        /// <summary>The read-out for a vehicle at <paramref name="state"/> about <paramref name="referenceBody"/> at <paramref name="time"/>.</summary>
        TargetReadout Compute(BodyId referenceBody, StateVector state, double time, PlanTarget target);
    }
}
