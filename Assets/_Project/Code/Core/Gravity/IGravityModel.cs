using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Orbits;

namespace Spatium.Core.Gravity
{
    /// <summary>
    /// The swappable gravity model (ADR-0013): the force field a vehicle feels, how it coasts, and when its
    /// reference body changes. Consumers never know which model is running.
    /// </summary>
    public interface IGravityModel
    {
        /// <summary>Gravitational acceleration (m/s²) at a position in <paramref name="referenceBody"/>'s BCI frame.</summary>
        Vector3d AccelerationAt(BodyId referenceBody, Vector3d position, double time);

        /// <summary>
        /// Force-free motion for <paramref name="dt"/> seconds (may be negative) from <paramref name="state"/> at
        /// <paramref name="time"/>, in <paramref name="referenceBody"/>'s frame. Does not change reference body;
        /// call <see cref="TryFindReferenceChange"/> first and stop there.
        /// </summary>
        StateVector Coast(BodyId referenceBody, StateVector state, double time, double dt);

        /// <summary>
        /// The first reference-body change within [<paramref name="time"/>, <paramref name="time"/> + <paramref name="horizon"/>]
        /// when coasting from <paramref name="state"/>; false when there is none. A state already outside its
        /// region and moving further out changes at <paramref name="time"/> itself.
        /// </summary>
        bool TryFindReferenceChange(BodyId referenceBody, StateVector state, double time, double horizon, out ReferenceChange change);
    }
}
