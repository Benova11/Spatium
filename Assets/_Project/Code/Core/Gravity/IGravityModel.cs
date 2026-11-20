using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Orbits;

namespace Spatium.Core.Gravity
{
    /// <summary>
    /// The swappable gravity model (ADR-0013): patched conics now, n-body later. Nothing outside Gravity knows which
    /// one is running.
    /// </summary>
    public interface IGravityModel
    {
        /// <summary>Gravitational acceleration (m/s²) at a BCI position of <paramref name="referenceBody"/>, in that frame.</summary>
        Vector3d AccelerationAt(BodyId referenceBody, Vector3d position, double time);

        /// <summary>Force-free motion from <paramref name="time"/> for <paramref name="dt"/> seconds; exact for conics.</summary>
        StateVector Coast(BodyId referenceBody, StateVector state, double time, double dt);

        /// <summary>Finds the first change of reference body within <paramref name="horizon"/> seconds, if any.</summary>
        bool TryFindReferenceChange(BodyId referenceBody, StateVector state, double time, double horizon, out ReferenceChange change);
    }
}
