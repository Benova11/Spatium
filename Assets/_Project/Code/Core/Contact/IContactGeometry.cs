using Spatium.Core.Vehicles;

namespace Spatium.Core.Contact
{
    /// <summary>
    /// Which points of a vehicle can touch the ground (brief §D): every fully deployed leg's pad, and the hull rims
    /// (<see cref="IVehicleExtents.HullRim"/>) of every part that is not a leg. A leg still moving, or stowed, touches nothing of
    /// its own (it lies against its host, whose hull does). Allocation-free once the buffer is large enough.
    /// </summary>
    public interface IContactGeometry
    {
        /// <summary>Writes the vehicle's candidates at <paramref name="time"/> to <paramref name="into"/> (grown if needed); returns how many.</summary>
        int Collect(VehicleState vehicle, double time, ref ContactCandidate[] into);

        /// <summary>
        /// The hull's touchdown limits on <paramref name="surface"/>: those of a part's <see cref="HullImpactModuleDefinition"/> (the first
        /// in part order), else <paramref name="defaults"/>' (the contact settings').
        /// </summary>
        SurfaceContactLimits HullLimits(VehicleState vehicle, Terrain.SurfaceKind surface, SurfaceContactTable defaults);
    }
}
