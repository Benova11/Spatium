using Spatium.Gameplay.Sky;

namespace Spatium.Gameplay.Cockpit
{
    /// <summary>
    /// The cockpit's exposure (return UX §11.4): while the interior is on screen the scene is exposed for the cabin, within the panel
    /// lighting mode's band — DAY for a sunlit cabin, NIGHT opened up for dark-adapted eyes (the window then overexposes, as it would).
    /// </summary>
    public sealed class CockpitExposureBand : IExposureBand
    {
        readonly ICockpitInterior _interior;
        readonly IPanelLighting _lighting;
        readonly CockpitSettings _settings;

        public CockpitExposureBand(ICockpitInterior interior, IPanelLighting lighting, CockpitSettings settings)
        {
            _interior = interior;
            _lighting = lighting;
            _settings = settings;
        }

        public bool Active => _interior.Shown;

        public double Min => _settings.Level(_lighting.Mode).minExposure;

        public double Max => _settings.Level(_lighting.Mode).maxExposure;
    }
}
