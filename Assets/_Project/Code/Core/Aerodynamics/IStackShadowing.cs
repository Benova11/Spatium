using Spatium.Core.Vehicles;

namespace Spatium.Core.Aerodynamics
{
    /// <summary>
    /// Which parts of a stack the air reaches (design §8: a reference-area model with shadowing along the stack). Pure
    /// geometry of the part placements: it does not depend on the flow, which only picks the windward end.
    /// </summary>
    public interface IStackShadowing
    {
        /// <summary>
        /// Fills <paramref name="into"/>[i] for every part i of <paramref name="vehicle"/> (parallel to
        /// <see cref="VehicleState.Parts"/>). The caller owns the buffer; it must hold at least the part count.
        /// </summary>
        void Compute(VehicleState vehicle, PartExposure[] into);

        /// <summary>
        /// The vehicle's exposure, computed once per part set and kept in <see cref="VehicleState.Exposure"/> (the one cache the
        /// aerodynamics, parachute and thermal phases share). The returned array is the cache's; at least the part count long.
        /// </summary>
        PartExposure[] Exposure(VehicleState vehicle);
    }
}
