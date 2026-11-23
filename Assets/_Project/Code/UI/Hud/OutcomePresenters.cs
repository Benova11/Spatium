using System;
using System.Text;
using Spatium.Core.Bodies;
using Spatium.Core.Recovery;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Hud;
using Spatium.Gameplay.Session;
using Spatium.UI.Formatting;

namespace Spatium.UI.Hud
{
    /// <summary>
    /// The vehicle-lost panel (UX return-and-entry §12, gate B8): while <see cref="IVehicleLostModel.Shown"/> the HUD hides and a centred
    /// panel gives the cause (the loss line's one wording), γ at the interface, the peak heat flux and the hottest bondline against its
    /// limit, and three ways on — the newest checkpoint (hidden without one), the launch (<c>F10</c>, the session key) and the hall — through
    /// <see cref="IRevertCommands"/> and the session commands. Built once each time it opens.
    /// </summary>
    public sealed class VehicleLostPresenter : IFramePresenter, IDisposable
    {
        readonly EntryHudView _view;
        readonly IVehicleLostModel _model;
        readonly IRevertCommands _reverts;
        readonly ISessionCommands _session;
        readonly IBodyCatalog _bodies;
        readonly IUnitFormatter _format;
        readonly EntryAlertText _loss;
        readonly FormattedValue _a = new FormattedValue();
        bool _bound, _shown;
        int _serial = -1;

        public VehicleLostPresenter(EntryHudView view, IVehicleLostModel model, IRevertCommands reverts, ISessionCommands session, IBodyCatalog bodies,
            IUnitFormatter format)
        {
            _view = view;
            _model = model;
            _reverts = reverts;
            _session = session;
            _bodies = bodies;
            _format = format;
            _loss = new EntryAlertText(format);
        }

        public void Present(float frameSeconds)
        {
            if (!_view.TryBind())
            {
                return;
            }

            if (!_bound)
            {
                _bound = true;
                _view.LostCheckpointClicked += RevertToCheckpoint;
                _view.LostLaunchClicked += RevertToLaunch;
                _view.LostHallClicked += ReturnToHall;
            }

            bool shown = _model.Shown;
            if (shown == _shown && (!shown || _model.Loss.Serial == _serial))
            {
                return;
            }

            _shown = shown;
            _serial = _model.Loss.Serial;
            if (!shown)
            {
                _view.SetLost(null, null, null);
                return;
            }

            IVehicleLossReadout loss = _model.Loss;
            _view.SetLost(_loss.Loss(loss.Kind, loss.Value, loss.Value2, loss.Body), Numbers(loss), CheckpointButton());
        }

        public void Dispose()
        {
            if (_bound)
            {
                _view.LostCheckpointClicked -= RevertToCheckpoint;
                _view.LostLaunchClicked -= RevertToLaunch;
                _view.LostHallClicked -= ReturnToHall;
            }
        }

        /// <summary><c>γ at EI −8.90 deg · peak heat 4.12 MW/m² · bondline 742 / 700 K</c>; a missing one reads —.</summary>
        string Numbers(IVehicleLossReadout loss)
        {
            var text = new StringBuilder(96);
            _format.FlightPathAngle(_model.InterfaceGamma, _a);
            text.Append("γ at EI ").Append(AlertText.WithUnit(_a));
            _format.HeatFlux(loss.PeakHeatFlux, _a);
            text.Append("   ·   peak heat ").Append(AlertText.WithUnit(_a));
            _format.Temperature(loss.PeakBond, _a);
            text.Append("   ·   bondline ").Append(_a.Text);
            _format.Temperature(loss.BondLimit, _a);
            return text.Append(" / ").Append(AlertText.WithUnit(_a)).ToString();
        }

        /// <summary><c>Revert to checkpoint - entry prep (Earth)</c>; null without one (the button hides).</summary>
        string CheckpointButton()
        {
            if (!_model.TryGetCheckpoint(out Checkpoint checkpoint))
            {
                return null;
            }

            // One wording for the action (the flight menu's, CheckpointText.Button).
            string body = !checkpoint.Body.IsNone && _bodies.Contains(checkpoint.Body) ? _bodies.Get(checkpoint.Body).Name : string.Empty;
            return CheckpointText.Button(checkpoint, body, string.Empty);
        }

        void RevertToCheckpoint() => _reverts.RevertToCheckpoint();

        void RevertToLaunch() => _reverts.RevertToLaunch();

        void ReturnToHall()
        {
            if (_session.CameFromAssembly) _session.RevertToAssembly(); else _session.ExitToEntry();
        }
    }

    /// <summary>
    /// The splashdown moment on the HUD (UX return-and-entry §10.3, gate B9): while <see cref="ISplashMoment.Active"/> the <c>CONTACT</c>
    /// chip shows by the speed block's <c>SPLASHDOWN 8.6 m/s</c>, the entry column collapses to <c>CHUTES · MAIN DEPLOYED</c> and γ, PRED
    /// and the ORBIT block hide.
    /// </summary>
    public sealed class SplashMomentPresenter : IFramePresenter
    {
        readonly EntryHudView _view;
        readonly ISplashMoment _moment;
        readonly IEntryHudModel _entry;
        bool _active;
        string _chutes = string.Empty, _chutesLine;
        int _lastSet = -2;

        public SplashMomentPresenter(EntryHudView view, ISplashMoment moment, IEntryHudModel entry)
        {
            _view = view;
            _moment = moment;
            _entry = entry;
        }

        public void Present(float frameSeconds)
        {
            if (!_view.TryBind())
            {
                return;
            }

            bool active = _moment.Active;
            string chutes = active ? ChutesLine() : string.Empty;
            if (active == _active && string.Equals(chutes, _chutes, StringComparison.Ordinal))
            {
                return;
            }

            _active = active;
            _chutes = chutes;
            _view.SetSplashMoment(active, chutes);
        }

        /// <summary>The last set out, as the CHUTES row names it: <c>CHUTES · MAIN DEPLOYED</c>.</summary>
        string ChutesLine()
        {
            int last = -1;
            var chutes = _entry.Chutes;
            for (int i = 0; i < chutes.Count; i++)
            {
                // Out, or cut free at contact (a set that flew): the last such set names the line.
                if (chutes[i].State == ParachuteCanopyState.Reefed || chutes[i].State == ParachuteCanopyState.Full || chutes[i].State == ParachuteCanopyState.Cut)
                {
                    last = i;
                }
            }

            // Built only when the last set out changes (no string per frame).
            if (last != _lastSet || _chutesLine == null)
            {
                _lastSet = last;
                _chutesLine = last < 0 ? "CHUTES · NONE OUT" : "CHUTES · " + chutes[last].Name.ToUpperInvariant() + " DEPLOYED";
            }

            return _chutesLine;
        }
    }
}
