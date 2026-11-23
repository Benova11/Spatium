namespace Spatium.UI.Hud
{
    /// <summary>The flight menu (<c>Esc</c>), for its key and scripted runs: open it (pausing the flight) or close it (resuming).</summary>
    public interface IFlightMenu
    {
        bool IsOpen { get; }

        void Open();

        void Close();

        /// <summary>Closes the menu and its pages and leaves the flight paused (after a load: living-vehicle UX §11.2, a load arrives paused).</summary>
        void CloseLeavingPaused();
    }
}
