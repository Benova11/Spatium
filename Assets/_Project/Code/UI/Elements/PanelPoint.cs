using UnityEngine;

namespace Spatium.UI.Elements
{
    /// <summary>The one conversion from screen pixels (from the bottom-left of a viewport) to panel pixels (from the top-left). Pure.</summary>
    public static class PanelPoint
    {
        /// <summary>A screen point (pixels from the bottom-left of a viewport) in panel pixels (from the top-left).</summary>
        public static Vector2 ToPanel(Vector2 screen, Vector2 viewport, Vector2 panel)
        {
            if (viewport.x < 1f || viewport.y < 1f)
            {
                return screen;
            }

            return new Vector2(screen.x * panel.x / viewport.x, (viewport.y - screen.y) * panel.y / viewport.y);
        }
    }
}
