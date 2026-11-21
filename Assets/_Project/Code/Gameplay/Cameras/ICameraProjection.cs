using UnityEngine;

namespace Spatium.Gameplay.Cameras
{
    /// <summary>The flight camera's projection this frame (the site mark in the world view, planning UX §7.3). Read-only.</summary>
    public interface ICameraProjection
    {
        /// <summary>The camera's pixel size.</summary>
        Vector2 PixelSize { get; }

        /// <summary>
        /// Projects a scene point to the camera's pixels (origin bottom-left) and gives the pixels a metre spans there; false when it is
        /// behind the camera.
        /// </summary>
        bool TryProject(Vector3 scene, out Vector2 pixels, out float pixelsPerMetre);
    }
}
