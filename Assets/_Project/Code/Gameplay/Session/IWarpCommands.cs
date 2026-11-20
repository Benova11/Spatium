namespace Spatium.Gameplay.Session
{
    /// <summary>Warp commands from the HUD and scripted runs.</summary>
    public interface IWarpCommands
    {
        void SetRate(double rate);

        void TogglePause();
    }
}
