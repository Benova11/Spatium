namespace Spatium.Gameplay.Cameras
{
    /// <summary>The flight camera's views (planning UX §7.7, return UX §11.1). The <c>V</c> cycle's order is the camera's strategy table.</summary>
    public enum CameraMode
    {
        /// <summary>The orbiting chase (ground-relative near an airless surface).</summary>
        Chase = 0,

        /// <summary>The DOWN look: beside the descent stage, looking down past a leg (below the ground height only).</summary>
        Down = 1,

        /// <summary>The commander's eye in a crewed capsule (return UX §11.1; whenever the active vehicle carries one with an interior).</summary>
        Cockpit = 2,

        /// <summary>The splashdown moment's three-quarter view of capsule and canopy (gate B9; offered only while the moment runs).</summary>
        Splash = 3,
    }
}
