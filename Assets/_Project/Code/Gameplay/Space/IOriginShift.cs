using UnityEngine;

namespace Spatium.Gameplay.Space
{
    /// <summary>
    /// Announces a re-anchoring of the floating origin (rules §11.4): things that live in scene space without a
    /// simulation position of their own (smoke, debris dust) must move by this much to stay where they were.
    /// </summary>
    public interface IOriginShift
    {
        /// <summary>How far ground-fixed scene content moved this frame because the origin re-anchored; zero otherwise.</summary>
        Vector3 ShiftThisFrame { get; }
    }
}
