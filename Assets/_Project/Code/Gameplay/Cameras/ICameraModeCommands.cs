namespace Spatium.Gameplay.Cameras
{
    /// <summary>The flight camera's <c>V</c> cycle as a command (the key, scripted runs).</summary>
    public interface ICameraModeCommands
    {
        /// <summary>The next view in the cycle: DOWN only when offered (<see cref="ICameraModeReader.NearGround"/>).</summary>
        void CycleMode();
    }
}
