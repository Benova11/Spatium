using UnityEngine;

namespace Spatium.Gameplay.Assembly
{
    /// <summary>A free node as the snap sees it: where it is on screen, whether it is in front of the camera, whether the held part fits.</summary>
    public readonly struct SnapCandidate
    {
        public SnapCandidate(Vector2 screenPosition, bool inFront, bool compatible)
        {
            ScreenPosition = screenPosition;
            InFront = inFront;
            Compatible = compatible;
        }

        /// <summary>Screen pixels from the bottom-left.</summary>
        public Vector2 ScreenPosition { get; }

        /// <summary>False when the node is behind the camera (never a candidate).</summary>
        public bool InFront { get; }

        /// <summary>The held part or sub-assembly can attach here (Core's attachment rules).</summary>
        public bool Compatible { get; }
    }
}
