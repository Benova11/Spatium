namespace Spatium.Gameplay.Cockpit
{
    /// <summary>
    /// The player's viewing preferences, read-only (return UX §11.1, §11.3, §11.4): reduce motion (no camera vibration, no flicker — the
    /// cockpit's shake and the entry plasma's light read it) and the HUD overlay in the cockpit. User options, not tunables: they live
    /// behind this reader, not in a settings asset.
    /// </summary>
    public interface IViewPreferences
    {
        bool ReduceMotion { get; }

        CockpitOverlay CockpitOverlay { get; }
    }

    /// <summary>
    /// The defaults until a settings screen and the save carry the player's choice: motion on, the minimal overlay.
    /// </summary>
    public sealed class DefaultViewPreferences : IViewPreferences
    {
        public bool ReduceMotion => false;

        public CockpitOverlay CockpitOverlay => CockpitOverlay.Minimal;
    }
}
