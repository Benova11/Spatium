namespace Spatium.Gameplay.Cameras
{
    /// <summary>The flight camera's view in the <c>V</c> cycle (planning UX §7.7), read-only.</summary>
    public interface ICameraModeReader
    {
        /// <summary>The selected view (kept while the map has the screen: <c>M</c> returns to it).</summary>
        CameraMode Mode { get; }

        /// <summary>
        /// The view the screen shows this frame: <paramref name="mode"/> is selected, offered and the flight camera has the screen (not
        /// the map). What draws only while a view is seen (the cockpit interior, its overlay) asks this, not <see cref="Mode"/>.
        /// </summary>
        bool IsShown(CameraMode mode);

        /// <summary>The DOWN look is offered (below the ground height on an airless body).</summary>
        bool NearGround { get; }
    }
}
