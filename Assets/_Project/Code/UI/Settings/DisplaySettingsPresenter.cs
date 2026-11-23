using System;
using Spatium.Gameplay.Session;
using Spatium.Services.Settings;
using VContainer.Unity;

namespace Spatium.UI.Settings
{
    /// <summary>A scene's UI panel as the display settings set it (the HUD's, the entry screen's).</summary>
    public interface IDisplayPanel
    {
        bool TryBind();

        /// <summary>The HUD's scale (UX §12: 80 … 150 %), applied to the scene's own elements (never the shared panel asset).</summary>
        void SetHudScale(float scale);

        /// <summary>Near-opaque panel plates (UX §12: high-contrast panels).</summary>
        void SetHighContrast(bool on);

        /// <summary>No fades (UX §12: reduce motion; flight HUD spec §2.4 "reduce-motion instant").</summary>
        void SetReduceMotion(bool on);
    }

    /// <summary>
    /// The display settings that the panel applies (living-vehicle UX §12; S6 T6b): HUD scale, high-contrast panels and the panel's fades (reduce motion), at once when they
    /// change, on the scene's own elements (the shared panel asset is never written). The sandbox runs it in its frame order, the entry screen as a tickable.
    /// </summary>
    public sealed class DisplaySettingsPresenter : IFramePresenter, ITickable
    {
        readonly IDisplayPanel _panel;
        readonly IUserSettings _settings;
        int _shown = -1;

        public DisplaySettingsPresenter(IDisplayPanel panel, IUserSettings settings)
        {
            _panel = panel;
            _settings = settings;
        }

        public void Tick() => Present(0f);

        public void Present(float frameSeconds)
        {
            if (_settings.Revision == _shown || !_panel.TryBind())
            {
                return;
            }

            _shown = _settings.Revision;
            _panel.SetHudScale((float)_settings.HudScale);
            _panel.SetHighContrast(_settings.HighContrast);
            _panel.SetReduceMotion(_settings.ReduceMotion);
        }

    }
}
