using UnityEngine;

namespace Spatium.Gameplay.Planning
{
    /// <summary>
    /// Time-on-path picking (planning UX §3.1 "cursor within 10 px of any drawn patch"), pure: the nearest point of a drawn
    /// polyline to the cursor, in screen pixels, and its instant interpolated between the two samples' times.
    /// </summary>
    public static class PathPicker
    {
        /// <summary>
        /// Searches <paramref name="screen"/>[0 .. <paramref name="count"/>) (screen pixels; segments whose ends are both
        /// off-screen or behind the camera, per <paramref name="visible"/>, are skipped) for the point nearest
        /// <paramref name="cursor"/>. True when it lies within <paramref name="maxPixels"/>: <paramref name="time"/> is interpolated
        /// along the nearest segment from <paramref name="times"/>, <paramref name="distance"/> and <paramref name="at"/> are its
        /// pixel distance and position.
        /// </summary>
        public static bool TryPick(Vector2 cursor, Vector2[] screen, bool[] visible, double[] times, int count, float maxPixels,
            out double time, out float distance, out Vector2 at)
        {
            time = double.NaN;
            distance = float.PositiveInfinity;
            at = cursor;
            for (int i = 0; i + 1 < count; i++)
            {
                if (!visible[i] || !visible[i + 1])
                {
                    continue;
                }

                Vector2 a = screen[i], b = screen[i + 1];
                Vector2 ab = b - a;
                float lengthSquared = ab.sqrMagnitude;
                float t = lengthSquared > 1e-9f ? Mathf.Clamp01(Vector2.Dot(cursor - a, ab) / lengthSquared) : 0f;
                Vector2 nearest = a + ab * t;
                float d = (cursor - nearest).magnitude;
                if (d < distance)
                {
                    distance = d;
                    at = nearest;
                    time = times[i] + (times[i + 1] - times[i]) * t;
                }
            }

            return distance <= maxPixels;
        }
    }
}
