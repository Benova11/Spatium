namespace Spatium.Gameplay.Cameras
{
    /// <summary>The flight camera's <c>V</c> cycle (planning UX §7.7).</summary>
    public enum CameraMode
    {
        /// <summary>The orbiting chase (ground-relative near an airless surface).</summary>
        Chase = 0,

        /// <summary>The DOWN look: beside the descent stage, looking down past a leg (below the ground height only).</summary>
        Down = 1,
    }
}
