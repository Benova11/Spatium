using System.Collections.Generic;
using Spatium.Core.Math;
using Spatium.Core.Terrain;

namespace Spatium.Gameplay.Terrain
{
    /// <summary>
    /// Where loose rocks lie on a body (pure, deterministic, visual only): each cell of a body-anchored grid holds a rock with a
    /// seeded chance, its diameter drawn from a cumulative size distribution N(&gt;D) ∝ D^−slope (many small, few large), placed on
    /// the height field and sunk into it. Only rocks big enough to see from the camera are kept, and none near the vehicle: a rock
    /// never lies under a pad when it appears (rocks are not part of the contact model).
    /// </summary>
    public interface IRockField
    {
        /// <summary>
        /// Fills <paramref name="rocks"/> (cleared first) with the rocks round <paramref name="camera"/> (body-fixed, m), none within
        /// the exclusion radius of <paramref name="vehicle"/>'s point on the ground; returns how many.
        /// </summary>
        int Collect(BodyHeightField field, double radius, Vector3d camera, Vector3d vehicle, int meshCount, List<RockInstance> rocks);
    }
}
