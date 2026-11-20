using UnityEngine;

namespace Spatium.Gameplay.Assembly
{
    /// <summary>
    /// The hall camera as the UI and the pointer see it this frame (read-only). The height ruler anchors on
    /// <see cref="TryProjectToScreen"/> of points on the vehicle axis (x = z = 0) at the datum plus a height.
    /// </summary>
    public interface IAssemblyCameraPose
    {
        /// <summary>Camera position, scene metres (hall floor centre is the origin).</summary>
        Vector3 Position { get; }

        /// <summary>Camera rotation.</summary>
        Quaternion Rotation { get; }

        /// <summary>The focus point's height on the vehicle axis above the hall floor, m.</summary>
        float FocusHeight { get; }

        /// <summary>Distance from the camera to the focus point, m.</summary>
        float Distance { get; }

        /// <summary>Increments whenever the camera's position or rotation changes (what is drawn over the hall can wait for it).</summary>
        int PoseRevision { get; }

        /// <summary>The ray from the camera through a screen point (pixels from the bottom-left).</summary>
        Ray PointerRay(Vector2 screenPosition);

        /// <summary>The camera's viewport in pixels (what screen positions are measured in; the UI maps them onto its panel).</summary>
        Vector2 ViewportSize { get; }

        /// <summary>Screen position (pixels from the bottom-left) of a scene point; false when it is behind the camera.</summary>
        bool TryProjectToScreen(Vector3 scenePoint, out Vector2 screenPosition);
    }
}
