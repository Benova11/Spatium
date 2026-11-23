using Spatium.Gameplay.Hud;
using Spatium.Gameplay.Session;
using Spatium.UI.Formatting;

namespace Spatium.UI.Hud
{
    /// <summary>
    /// The alert line of <see cref="FlightHudView"/> (spec §2.5): the current alert's level and words, the others badge, and the
    /// vehicle-lost line's revert action (split from <see cref="FlightHudPresenter"/>).
    /// </summary>
    public sealed class AlertLinePresenter : IFramePresenter
    {
        readonly FlightHudView _view;
        readonly IAlertFeed _alerts;
        readonly HudCommands _commands;
        readonly AlertText _alertText;
        bool _initialised;
        int _lastAlertLevel = -2, _lastOthers = -1;
        bool _lastAlertAction;

        public AlertLinePresenter(FlightHudView view, IAlertFeed alerts, IUnitFormatter format, HudCommands commands)
        {
            _view = view;
            _alerts = alerts;
            _commands = commands;
            _alertText = new AlertText(format);
        }

        public void Present(float frameSeconds)
        {
            if (!_view.TryBind())
            {
                return;
            }

            if (!_initialised)
            {
                _initialised = true;
                _view.AlertActionClicked += () => _commands.Reverts.RevertToLaunch();
                _view.SetRegionClass(HudRegion.AlertAction, "alert-action--none", true);
            }

            PresentAlert();
        }

        void PresentAlert()
        {
            int level = _alerts.HasAlert ? (int)_alerts.Current.Level : -1;
            if (level != _lastAlertLevel)
            {
                _lastAlertLevel = level;
                _view.SetRegionClass(HudRegion.AlertLine, "alert-line--none", level < 0);
                for (int i = 0; i < AlertText.LevelCount; i++)
                {
                    _view.SetRegionClass(HudRegion.AlertLine, AlertText.LevelClassAt(i), i == level);
                }

                if (level >= 0)
                {
                    _view.SetText(HudText.AlertLevel, AlertText.LevelWord((AlertLevel)level));
                }
            }

            if (_alerts.HasAlert && _alertText.Update(_alerts.Current))
            {
                _view.SetText(HudText.AlertText, _alertText.Text);
            }

            // Spec §2.5: the vehicle-lost warning carries its action, [Revert to launch].
            bool action = _alerts.HasAlert && _alerts.Current.Kind == AlertKind.VehicleDestroyed;
            if (action != _lastAlertAction)
            {
                _lastAlertAction = action;
                _view.SetRegionClass(HudRegion.AlertAction, "alert-action--none", !action);
            }

            int others = _alerts.HasAlert ? _alerts.OthersCount : 0;
            if (others != _lastOthers)
            {
                _lastOthers = others;
                _view.SetRegionClass(HudRegion.AlertBadge, "alert-badge--none", others == 0);
                if (others > 0)
                {
                    _view.SetText(HudText.AlertBadge, "+" + others);
                }
            }
        }
    }
}
