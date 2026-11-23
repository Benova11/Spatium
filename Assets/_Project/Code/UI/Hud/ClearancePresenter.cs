using Spatium.Gameplay.Hud;
using Spatium.Gameplay.Session;
using Spatium.UI.Formatting;

namespace Spatium.UI.Hud
{
    /// <summary>
    /// The airless ascent's <c>CLR 424 m in 14s</c> row in the altitude block (UX return-and-entry §6.1, gate S9) from <see cref="IClearanceModel"/>:
    /// shown, text and grade as the model decides; text set only when the formatted value changes.
    /// </summary>
    public sealed class ClearancePresenter : IFramePresenter
    {
        readonly LandingHudView _view;
        readonly IClearanceModel _model;
        readonly IUnitFormatter _format;
        readonly FormattedValue _least = new FormattedValue(), _range = new FormattedValue();
        bool _shown = true;
        ReadoutLevel _level = (ReadoutLevel)(-1);

        public ClearancePresenter(LandingHudView view, IClearanceModel model, IUnitFormatter format)
        {
            _view = view;
            _model = model;
            _format = format;
        }

        public void Present(float frameSeconds)
        {
            if (!_view.TryBind())
            {
                return;
            }

            bool shown = _model.Shown;
            if (shown != _shown)
            {
                _shown = shown;
                _view.SetRegionClass(LandingHudRegion.ClrRow, "clr-row--none", !shown);
            }

            if (!shown)
            {
                return;
            }

            if (_format.Distance(_model.Least, _least))
            {
                _view.SetText(LandingHudText.ClrValue, _least.Text);
                _view.SetText(LandingHudText.ClrUnit, _least.Unit);
            }

            // Gate S9: it read `CLR 31 m@ 0 m`. The time to the least clearance, spaced from the unit; `now` when it is here.
            if (_format.TimeTo(_model.Time, _range))
            {
                _view.SetText(LandingHudText.ClrRange, _model.Time < 1.0 ? " now" : " in " + _range.Text);
            }

            if (_model.Level != _level)
            {
                _level = _model.Level;
                _view.SetTextClass(LandingHudText.ClrValue, "clr-value--caution", _level == ReadoutLevel.Caution);
                _view.SetTextClass(LandingHudText.ClrValue, "clr-value--warning", _level == ReadoutLevel.Warning);
            }
        }
    }
}
