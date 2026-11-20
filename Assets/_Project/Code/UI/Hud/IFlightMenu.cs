namespace Spatium.UI.Hud
{
    /// <summary>The flight menu (<c>Esc</c>), for its key and scripted runs: open it (pausing the flight) or close it (resuming).</summary>
    public interface IFlightMenu
    {
        bool IsOpen { get; }

        void Open();

        void Close();
    }
}
