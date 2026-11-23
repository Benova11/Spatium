using System.Collections.Generic;
using Spatium.Core.Simulation;
using Spatium.Gameplay.Hud;
using Spatium.Gameplay.Session;
using Spatium.UI.Formatting;

namespace Spatium.UI.Hud
{
    /// <summary>
    /// The warp block of <see cref="FlightHudView"/> (spec §4): the rate, the ladder's rungs (current, requested, above the limit) and the
    /// limit's reason line, recomputed from the model every frame and touched only when its text changes (split from
    /// <see cref="FlightHudPresenter"/>).
    /// </summary>
    public sealed class WarpBlockPresenter : IFramePresenter
    {
        readonly FlightHudView _view;
        readonly IFlightHudModel _model;
        readonly IUnitFormatter _format;
        readonly HudCommands _commands;
        readonly WarpLimitText _warpReason;
        readonly FormattedValue _rate = new FormattedValue();
        bool _initialised;
        int _lastRung = -2, _lastRequestedRung = -2;

        public WarpBlockPresenter(FlightHudView view, IFlightHudModel model, IUnitFormatter format, HudCommands commands)
        {
            _view = view;
            _model = model;
            _format = format;
            _commands = commands;
            _warpReason = new WarpLimitText(format);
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
                IReadOnlyList<double> rungs = _commands.Ladder.Rungs;
                var labels = new string[rungs.Count];
                for (int i = 0; i < rungs.Count; i++)
                {
                    labels[i] = _format.WarpRung(rungs[i]);
                }

                _view.BuildRungs(labels, _commands.Ladder.PhysicsRungCount - 1);
                _view.RungClicked += index => _commands.Warp.SetRate(_commands.Ladder.Rungs[index]);
            }

            PresentWarp();
        }

        bool _pausedShown;

        void PresentWarp()
        {
            if (_model.Paused)
            {
                // Gate N2: one honest reading while paused — PAUSED in the warp field, not WARP ×0.
                if (!_pausedShown)
                {
                    _pausedShown = true;
                    _view.SetText(HudText.WarpRate, "PAUSED");
                }
            }
            else if (_format.WarpRate(_model.WarpEffective, _rate) || _pausedShown)
            {
                _pausedShown = false;
                _view.SetText(HudText.WarpRate, _rate.Text);
            }

            IReadOnlyList<double> rungs = _commands.Ladder.Rungs;
            int current = Rung(rungs, _model.WarpEffective);
            int requested = Rung(rungs, _model.WarpRequested);
            int allowed = Rung(rungs, _model.WarpLimitMax);
            if (current != _lastRung || requested != _lastRequestedRung || allowed != _lastAllowedRung)
            {
                _lastRung = current;
                _lastRequestedRung = requested;
                _lastAllowedRung = allowed;
                for (int i = 0; i < rungs.Count; i++)
                {
                    // Spec §4: rungs above the limit dimmed, a tick on the highest one allowed.
                    _view.SetRungClass(i, "rung--current", i == current);
                    _view.SetRungClass(i, "rung--requested", i == requested && requested != current);
                    _view.SetRungClass(i, "rung--limited", i > allowed);
                    _view.SetRungClass(i, "rung--edge", i == allowed && allowed < rungs.Count - 1);
                }
            }

            WarpLimitReason reason = _model.WarpLimitReason;
            if (_warpReason.Update(reason, _model.WarpLimitBody, _model.WarpLimitAltitude, _model.WarpLimitVehicle) || reason != _lastReason)
            {
                _lastReason = reason;
                bool none = reason == WarpLimitReason.None;
                _view.SetText(HudText.WarpReason, none ? string.Empty : "max " + _format.WarpRung(_model.WarpLimitMax) + "x - " + _warpReason.Text);
                _view.SetRegionClass(HudRegion.WarpReason, "warp-reason--empty", none);
            }
            else if (reason != WarpLimitReason.None && _model.WarpLimitMax != _lastLimitMax)
            {
                _view.SetText(HudText.WarpReason, "max " + _format.WarpRung(_model.WarpLimitMax) + "x - " + _warpReason.Text);
            }

            _lastLimitMax = _model.WarpLimitMax;
        }

        WarpLimitReason _lastReason = (WarpLimitReason)(-1);
        double _lastLimitMax = -1;
        int _lastAllowedRung = -2;

        static int Rung(IReadOnlyList<double> rungs, double rate)
        {
            if (rate <= 0)
            {
                return -1;
            }

            int index = 0;
            for (int i = 0; i < rungs.Count; i++)
            {
                if (rungs[i] <= rate * 1.0000001)
                {
                    index = i;
                }
            }

            return index;
        }
    }
}
