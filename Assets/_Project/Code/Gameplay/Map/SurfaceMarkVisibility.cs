using UnityEngine;

namespace Spatium.Gameplay.Map
{
    /// <summary>
    /// When the map draws the marks a body carries — the return's entry interface, splash point, footprint and ground track (UX gate
    /// B6) — pure: only while the body's disc, as projected this frame, reaches into the viewport and is at least the minimum size on
    /// screen. A body behind the camera, wholly off-screen or a few pixels across carries no marks (they would float detached from it).
    /// </summary>
    public static class SurfaceMarkVisibility
    {
        /// <summary>
        /// True when the disc centred at <paramref name="centre"/> (screen pixels, bottom-left origin) with radius
        /// <paramref name="radiusPixels"/> is in front of the camera, at least <paramref name="minRadiusPixels"/> in radius and overlaps the
        /// <paramref name="viewport"/>.
        /// </summary>
        public static bool Shown(bool inFront, Vector2 centre, float radiusPixels, Vector2 viewport, float minRadiusPixels)
        {
            if (!inFront || !(radiusPixels >= minRadiusPixels))
            {
                return false;
            }

            return centre.x + radiusPixels >= 0f && centre.x - radiusPixels <= viewport.x
                   && centre.y + radiusPixels >= 0f && centre.y - radiusPixels <= viewport.y;
        }
    }
}
