using Spatium.Gameplay.Hud;
using Spatium.Gameplay.Session;
using Spatium.UI.Formatting;

namespace Spatium.UI.Hud
{
    /// <summary>
    /// The SURFACE block's LIFT-OFF row (UX return-and-entry §5.2) from <see cref="ISurfaceWindowModel"/>:
    /// <c>LIFT-OFF  any time - plane 1.2 deg to the Moon's orbit</c> when flat, else <c>LIFT-OFF  best in 7h 20m - TEI 1 012 m/s (now 1 380)</c>.
    /// Rebuilt only when a shown value changes.
    /// </summary>
    public sealed class SurfaceWindowPresenter : IFramePresenter
    {
        readonly LandingHudView _view;
        readonly ISurfaceWindowModel _model;
        readonly ILandingHudModel _landing;
        readonly IUnitFormatter _format;
        readonly FormattedValue _a = new FormattedValue(), _b = new FormattedValue(), _c = new FormattedValue();
        bool _lastShown = true, _lastFlat;

        public SurfaceWindowPresenter(LandingHudView view, ISurfaceWindowModel model, ILandingHudModel landing, IUnitFormatter format)
        {
            _view = view;
            _model = model;
            _landing = landing;
            _format = format;
        }

        public void Present(float frameSeconds)
        {
            if (!_view.TryBind())
            {
                return;
            }

            bool shown = _model.Shown;
            bool changed = shown != _lastShown || _model.Flat != _lastFlat;
            _lastShown = shown;
            _lastFlat = _model.Flat;
            if (!shown)
            {
                if (changed)
                {
                    _view.SetText(LandingHudText.SurfaceLiftOff, string.Empty);
                }

                return;
            }

            var window = _model.Window;
            if (_model.Flat)
            {
                if (_format.Degrees(window.Now.PlaneInclination, _a) || changed)
                {
                    _view.SetText(LandingHudText.SurfaceLiftOff, "LIFT-OFF  any time - plane " + AlertText.WithUnit(_a) + " to the " + _landing.StayBodyName + "'s orbit");
                }

                return;
            }

            if (_format.TimeTo(_model.TimeToBest, _a) | _format.DeltaV(window.Best.TeiDeltaV, _b) | _format.DeltaV(window.Now.TeiDeltaV, _c) || changed)
            {
                _view.SetText(LandingHudText.SurfaceLiftOff, "LIFT-OFF  best in " + _a.Text + " - TEI " + AlertText.WithUnit(_b) + " (now " + _c.Text + ")");
            }
        }
    }
}
