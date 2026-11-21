namespace Spatium.Gameplay.Cameras
{
    /// <summary>The flight camera's view in the <c>V</c> cycle (planning UX §7.7), read-only.</summary>
    public interface ICameraModeReader
    {
        CameraMode Mode { get; }

        /// <summary>The DOWN look is offered (below the ground height on an airless body).</summary>
        bool NearGround { get; }
    }
}
