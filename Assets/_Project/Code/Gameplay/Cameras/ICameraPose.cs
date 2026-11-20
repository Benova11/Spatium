using UnityEngine;

namespace Spatium.Gameplay.Cameras
{
    /// <summary>Where the flight camera (and its audio listener) stands this frame, in scene space. Read-only.</summary>
    public interface ICameraPose
    {
        /// <summary>The camera's scene position, as last set by the camera presenter.</summary>
        Vector3 Position { get; }

        /// <summary>The direction the camera looks, scene space (unit).</summary>
        Vector3 Forward { get; }
    }
}
