using Spatium.Services.Audio;
using Spatium.Services.Rendering;
using Spatium.Services.Settings;

namespace Spatium.Gameplay.Session
{
    /// <summary>
    /// The player's volumes, applied at once (living-vehicle UX §12; S6 T6b): master, effects and ambience onto the audio service's own gains
    /// (a mute the runtime environment demands — headless runs — still wins; nothing is played here).
    /// </summary>
    public sealed class AudioVolumePresenter : IFramePresenter
    {
        readonly IUserSettings _settings;
        readonly IAudioVolumes _volumes;
        int _shown = -1;

        public AudioVolumePresenter(IUserSettings settings, IAudioVolumes volumes)
        {
            _settings = settings;
            _volumes = volumes;
        }

        public void Present(float frameSeconds)
        {
            if (_settings.Revision == _shown)
            {
                return;
            }

            _shown = _settings.Revision;
            _volumes.SetVolumes((float)_settings.MasterVolume, (float)_settings.EffectsVolume, (float)_settings.AmbienceVolume);
        }
    }

    /// <summary>
    /// The player's graphics quality, applied when it changes in flight (UX §12; S6 T6b): the tier's shadows and sky features through the
    /// graphics service at once; terrain detail reads the tier the session started with (the next flight takes the new one). The session's
    /// startup applies the starting tier.
    /// </summary>
    public sealed class GraphicsQualityPresenter : IFramePresenter
    {
        readonly IUserSettings _settings;
        readonly IGraphicsQualityService _quality;
        readonly GraphicsQualityTiers _tiers;
        QualityChoice _applied;
        bool _seeded;

        public GraphicsQualityPresenter(IUserSettings settings, IGraphicsQualityService quality, GraphicsQualityTiers tiers)
        {
            _settings = settings;
            _quality = quality;
            _tiers = tiers;
        }

        public void Present(float frameSeconds)
        {
            QualityChoice choice = _settings.Quality;
            if (!_seeded)
            {
                _seeded = true;
                _applied = choice;
                return;
            }

            if (choice != _applied)
            {
                _applied = choice;
                _quality.Apply(_tiers.Tier(choice));
            }
        }
    }
}
