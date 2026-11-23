using Spatium.Services.Settings;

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
    /// The viewing preferences as the player set them (living-vehicle UX §12; S6 T6b): a reader over the settings file, so a change on the
    /// settings screen applies at once.
    /// </summary>
    public sealed class UserViewPreferences : IViewPreferences
    {
        readonly IUserSettings _settings;

        public UserViewPreferences(IUserSettings settings)
        {
            _settings = settings;
        }

        public bool ReduceMotion => _settings.ReduceMotion;

        /// <summary>The settings' choice as the cockpit's overlay (the same three, in the same order).</summary>
        public CockpitOverlay CockpitOverlay => (CockpitOverlay)(int)_settings.CockpitOverlay;
    }
}
