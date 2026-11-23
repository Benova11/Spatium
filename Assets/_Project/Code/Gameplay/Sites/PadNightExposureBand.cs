using Spatium.Gameplay.Sky;

namespace Spatium.Gameplay.Sites
{
    /// <summary>
    /// The camera operator's say on the floodlit pad at night (Sprint 6 T2): within <see cref="LaunchLookSettings.FloodlitRange"/> of the
    /// site with its floodlights on, the exposure holds at <see cref="LaunchLookSettings.FloodlitExposure"/> — the lit vehicle and tower
    /// read, the sky stays dark — easing back to the night's own exposure as the lights dim at dawn.
    /// </summary>
    public sealed class PadNightExposureBand : IExposureBand
    {
        readonly IPadFloodlights _floodlights;
        readonly LaunchLookSettings _settings;

        public PadNightExposureBand(IPadFloodlights floodlights, LaunchLookSettings settings)
        {
            _floodlights = floodlights;
            _settings = settings;
        }

        public bool Active => _floodlights.Level > 0.05f && _floodlights.FocusDistance < _settings.FloodlitRange;

        // Through dusk the band's floor rises with the lights; full on, it holds the floodlit exposure.
        public double Min => _settings.FloodlitExposure - _settings.FloodlitDuskFloor * (1.0 - _floodlights.Level);

        public double Max => _settings.FloodlitExposure + _settings.FloodlitHeadroom + _settings.FloodlitDuskCeiling * (1.0 - _floodlights.Level);
    }
}
