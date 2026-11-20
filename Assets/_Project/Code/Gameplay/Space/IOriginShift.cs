using UnityEngine;

namespace Spatium.Gameplay.Space
{
    /// <summary>
    /// Announces every move of the floating origin relative to the rotating body (rules §11.4): things that live in scene
    /// space without a simulation position of their own and are carried by the body's air (smoke, debris dust) must move by
    /// this much each frame to stay where they were over the ground.
    /// </summary>
    public interface IOriginShift
    {
        /// <summary>
        /// How far body-fixed scene content moved relative to the origin this frame: the previous origin, carried with the
        /// rotating body to this frame's render time, minus the new origin, in scene space. Zero while the origin is anchored
        /// to the surface; the jump on a re-anchor or on leaving the anchor; the focus's body-fixed motion while the origin
        /// rides it.
        /// </summary>
        Vector3 ShiftThisFrame { get; }
    }
}
