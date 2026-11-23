using UnityEngine;

namespace Spatium.Gameplay.Sea
{
    /// <summary>
    /// The sea under the focus this frame, read-only (set by <see cref="OceanPresenter"/>; the floating capsule and the splash read it):
    /// whether there is one, its frame in the scene and the pattern coordinates the waves are drawn in.
    /// </summary>
    public interface IOceanFrame
    {
        /// <summary>The origin's body has a sea and the waves are set this frame.</summary>
        bool Active { get; }

        /// <summary>The simulation time the sea is drawn for, s.</summary>
        double Time { get; }

        /// <summary>Scene unit vectors at the sea-level point under the focus.</summary>
        Vector3 Up { get; }

        Vector3 East { get; }

        Vector3 North { get; }

        /// <summary>The sunlight on the sea there, lux (direct sunlight after the air, plus the sky's share; dark at night).</summary>
        float Sunlight { get; }

        /// <summary>The waves' pattern coordinate (east, north, m) of a scene position near the focus.</summary>
        Vector2 PatternOf(Vector3 scenePosition);

        /// <summary>The scene position of the mean sea surface under a scene position near the focus.</summary>
        Vector3 SeaLevelUnder(Vector3 scenePosition);
    }
}
