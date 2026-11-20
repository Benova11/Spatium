using UnityEngine;

namespace Spatium.Gameplay.Map
{
    /// <summary>Time-on-path picking on what the map drew this frame (screen pixels from the bottom-left).</summary>
    public interface IMapPathPicking
    {
        /// <summary>The nearest point of the drawn plan (current and planned patches) within <paramref name="maxPixels"/>: its time and screen point.</summary>
        bool TryPickPlan(Vector2 cursor, float maxPixels, out double time, out Vector2 at);

        /// <summary>The same on the path without the node being moved (valid while a node is moved in time).</summary>
        bool TryPickMoveBase(Vector2 cursor, float maxPixels, out double time, out Vector2 at);
    }
}
