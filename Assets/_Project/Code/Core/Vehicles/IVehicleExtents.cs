using System.Collections.Generic;
using Spatium.Core.Math;

namespace Spatium.Core.Vehicles
{
    /// <summary>
    /// The one home for a vehicle's physical extent: how far its parts reach along a direction, measured in the vehicle
    /// frame from its origin (the blueprint's reference point). Contact and pad placement read it.
    /// </summary>
    public interface IVehicleExtents
    {
        /// <summary>min over every part's bounding cylinder of x·<paramref name="up"/> (vehicle frame; <paramref name="up"/> is a unit vector), m.</summary>
        double LowestPoint(IReadOnlyList<IPartReader> parts, Vector3d up);

        /// <summary>The same for one part's bounding cylinder.</summary>
        double LowestPoint(IPartReader part, Vector3d up);

        /// <summary>The same for a blueprint not yet built.</summary>
        double LowestPoint(VehicleBlueprint blueprint, Vector3d up);

        /// <summary>
        /// The hull contact points of one part: <see cref="VehicleExtents.RimPointsPerEnd"/> points evenly round each end rim of
        /// its bounding cylinder, written to <paramref name="into"/> (vehicle frame, at least 2 × that long); returns how many.
        /// </summary>
        int HullRim(IPartReader part, Vector3d[] into);

        /// <summary>The same for one placed part of a blueprint (its rotation included).</summary>
        double LowestPoint(PartPlacement part, Vector3d up);
    }
}
