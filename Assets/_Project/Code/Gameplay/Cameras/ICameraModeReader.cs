namespace Spatium.Gameplay.Cameras
{
    /// <summary>The flight camera's view in the <c>V</c> cycle (planning UX §7.7), and the cycle itself for scripted runs.</summary>
    public interface ICameraModeReader
    {
        CameraMode Mode { get; }

        /// <summary>The DOWN look is offered (below the ground height on an airless body).</summary>
        bool NearGround { get; }

        /// <summary>The next view in the cycle (<c>V</c>): DOWN only when offered.</summary>
        void CycleMode();
    }
}
