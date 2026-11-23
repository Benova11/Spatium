using UnityEngine;

namespace Spatium.Gameplay.Hud
{
    /// <summary>
    /// The designated site as the flight view sees it (planning UX §7.3 "Designated site … on terrain, constant px size"): where it
    /// projects, the leg footprint's and DESCENT's reachable footprint's radii in pixels, and its range. Refreshed once per frame
    /// after the camera.
    /// </summary>
    public interface IWorldSiteMark
    {
        /// <summary>The target is a site on the vehicle's body, in front of the flight camera, with the flight view up.</summary>
        bool Visible { get; }

        /// <summary>Camera pixels, origin bottom-left.</summary>
        Vector2 ScreenPosition { get; }

        /// <summary>The camera's pixel size (to convert to panel pixels).</summary>
        Vector2 ScreenSize { get; }

        /// <summary>The leg footprint's radius at the site, camera pixels.</summary>
        float FootprintPixels { get; }

        /// <summary>DESCENT's reachable footprint's radius (APPROACH), camera pixels; 0 otherwise.</summary>
        float ReachPixels { get; }

        /// <summary>Range from the point below the vehicle, m.</summary>
        double Range { get; }

        /// <summary>A drop line from a point above the site down to it shows (low over the ground: UX return-and-entry §16).</summary>
        bool DropLine { get; }

        /// <summary>The drop line's top, camera pixels (origin bottom-left).</summary>
        Vector2 DropTop { get; }
    }
}
