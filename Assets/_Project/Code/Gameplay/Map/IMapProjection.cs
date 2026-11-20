using Spatium.Core.Bodies;
using Spatium.Core.Math;
using UnityEngine;

namespace Spatium.Gameplay.Map
{
    /// <summary>
    /// The map's world-to-screen mapping for this frame (set by the map presenter after the camera moved): positions relative
    /// to the root body (double) become map units around the focus, then screen pixels. Read by the map's other presenters.
    /// </summary>
    public interface IMapProjection
    {
        /// <summary>The map is open and the projection is current.</summary>
        bool MapOpen { get; }

        /// <summary>The frame's render time, s since J2000.</summary>
        double Time { get; }

        /// <summary>The draw frame's body and its position relative to the root at <see cref="Time"/>.</summary>
        BodyId FrameBody { get; }

        Vector3d FrameBodyInRoot { get; }

        /// <summary>The camera's distance to the focus, m.</summary>
        double ViewDistance { get; }

        /// <summary>Map units per metre.</summary>
        double Scale { get; }

        /// <summary>Metres per screen pixel at the focus.</summary>
        double MetresPerPixel { get; }

        /// <summary>Map units per screen pixel at the focus (constant screen widths, dash lengths).</summary>
        float UnitsPerPixel { get; }

        /// <summary>The camera's pixel size.</summary>
        Vector2 ViewportPixels { get; }

        /// <summary>The camera's right and up axes in map space (billboarded circles).</summary>
        Vector3 CameraRight { get; }

        Vector3 CameraUp { get; }

        /// <summary>A root-relative position in map units.</summary>
        Vector3 ToMap(Vector3d positionInRoot);

        /// <summary>A map position on the screen (pixels from the bottom-left); false when behind the camera.</summary>
        bool ToScreen(Vector3 mapPosition, out Vector2 screen);

        /// <summary>True when a screen point lies inside the viewport.</summary>
        bool OnScreen(Vector2 screen);
    }
}
