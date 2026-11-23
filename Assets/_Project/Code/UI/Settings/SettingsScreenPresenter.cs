using System;
using Spatium.Services.Input;
using Spatium.Services.Settings;
using Spatium.UI.Formatting;
using Spatium.UI.Hud;
using Spatium.UI.Saves;

namespace Spatium.UI.Settings
{
    /// <summary>The settings screen (UX §12) for the menus that open it.</summary>
    public interface ISettingsScreen : IMenuPage
    {
        void Open();
    }

    /// <summary>
    /// The settings screen (living-vehicle UX §12; S6 T6b): shows the player's settings and turns each click and drag into the settings writer
    /// (which applies it at once and writes the file); the key reference from the input adapters, with the Mac <c>fn</c> note. Follows the
    /// settings' revision, so a reset or another screen's change shows at once. Decides nothing: the limits are the settings'.
    /// </summary>
    public sealed class SettingsScreenPresenter : ISettingsScreen, IDisposable
    {
        readonly SettingsScreenView _view;
        readonly IUserSettings _settings;
        readonly IUserSettingsWriter _writer;
        readonly IKeyReference _keys;
        readonly IUnitFormatter _format;
        readonly FormattedValue _percent = new FormattedValue();
        bool _bound, _keysShown;
        int _shown = -1;

        public SettingsScreenPresenter(SettingsScreenView view, IUserSettings settings, IUserSettingsWriter writer, IKeyReference keys,
            IUnitFormatter format)
        {
            _format = format;
            _view = view;
            _settings = settings;
            _writer = writer;
            _keys = keys;
        }

        public bool IsOpen { get; private set; }

        public void Present()
        {
            if (!Bind() || !IsOpen || _settings.Revision == _shown)
            {
                return;
            }

            Show();
        }

        public void Open()
        {
            if (!Bind())
            {
                return;
            }

            if (!_keysShown)
            {
                _keysShown = true;
                _view.SetKeys(_keys.Rows, SaveText.MacFunctionKeys);
            }

            IsOpen = true;
            _view.SetOpen(true);
            Show();
        }

        public bool TryStepBack()
        {
            if (!IsOpen)
            {
                return false;
            }

            Close();
            return true;
        }

        public void Dispose()
        {
            if (!_bound)
            {
                return;
            }

            _view.ChoiceClicked -= OnChoice;
            _view.SliderMoved -= OnSlider;
            _view.ResetClicked -= _writer.Reset;
            _view.HintsAgainClicked -= _writer.ShowHintsAgain;
            _view.CloseClicked -= Close;
        }

        bool Bind()
        {
            if (_bound)
            {
                return true;
            }

            if (!_view.TryBind())
            {
                return false;
            }

            _bound = true;
            _view.ChoiceClicked += OnChoice;
            _view.SliderMoved += OnSlider;
            _view.ResetClicked += _writer.Reset;
            _view.HintsAgainClicked += _writer.ShowHintsAgain;
            _view.CloseClicked += Close;
            _view.SetOpen(false);
            return true;
        }

        void Close()
        {
            IsOpen = false;
            _view.SetOpen(false);
        }

        void Show()
        {
            _shown = _settings.Revision;
            _view.SetChoice(SettingsChoice.Overlay, (int)_settings.CockpitOverlay);
            _view.SetChoice(SettingsChoice.Motion, _settings.ReduceMotion ? 1 : 0);
            _view.SetChoice(SettingsChoice.Contrast, _settings.HighContrast ? 1 : 0);
            _view.SetChoice(SettingsChoice.Hints, _settings.Hints ? 0 : 1);
            _view.SetChoice(SettingsChoice.Quality, (int)_settings.Quality);
            int scale = (int)Math.Round(_settings.HudScale * 10);
            _view.SetSlider(SettingsSlider.HudScale, scale, Percent(_settings.HudScale));
            ShowVolume(SettingsSlider.Master, _settings.MasterVolume);
            ShowVolume(SettingsSlider.Effects, _settings.EffectsVolume);
            ShowVolume(SettingsSlider.Ambience, _settings.AmbienceVolume);
        }

        void ShowVolume(SettingsSlider slider, double gain)
        {
            _view.SetSlider(slider, (int)Math.Round(gain * 100), Percent(gain));
        }

        void OnChoice(SettingsChoice choice, int index)
        {
            switch (choice)
            {
                case SettingsChoice.Overlay:
                    _writer.SetCockpitOverlay((OverlayChoice)index);
                    break;
                case SettingsChoice.Motion:
                    _writer.SetReduceMotion(index == 1);
                    break;
                case SettingsChoice.Contrast:
                    _writer.SetHighContrast(index == 1);
                    break;
                case SettingsChoice.Hints:
                    _writer.SetHints(index == 0);
                    break;
                case SettingsChoice.Quality:
                    _writer.SetQuality((QualityChoice)index);
                    break;
            }
        }

        void OnSlider(SettingsSlider slider, int value)
        {
            switch (slider)
            {
                case SettingsSlider.HudScale:
                    _writer.SetHudScale(value / 10.0);
                    break;
                case SettingsSlider.Master:
                    _writer.SetMasterVolume(value / 100.0);
                    break;
                case SettingsSlider.Effects:
                    _writer.SetEffectsVolume(value / 100.0);
                    break;
                case SettingsSlider.Ambience:
                    _writer.SetAmbienceVolume(value / 100.0);
                    break;
            }
        }

        string Percent(double fraction)
        {
            _format.Percent(fraction, _percent);
            return AlertText.WithUnit(_percent);
        }
    }
}
