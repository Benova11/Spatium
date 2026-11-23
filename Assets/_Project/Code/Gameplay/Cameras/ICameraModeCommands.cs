namespace Spatium.Gameplay.Cameras
{
    /// <summary>The flight camera's <c>V</c> cycle as a command (the key, scripted runs).</summary>
    public interface ICameraModeCommands
    {
        /// <summary>The next view in the cycle: views not offered now are skipped.</summary>
        void CycleMode();

        /// <summary>Switches straight to <paramref name="mode"/> (scripted runs); false, and no change, when it is not offered now.</summary>
        bool Select(CameraMode mode);
    }
}
