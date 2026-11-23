using System;
using Spatium.Core.Bodies;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Hud;
using Spatium.Gameplay.Session;
using Spatium.UI.Formatting;

namespace Spatium.UI.Hud
{
    /// <summary>
    /// The crew-lost panel (UX living-vehicle §6.4, the vehicle-lost panel's pattern): while <see cref="ICrewLostModel.Shown"/> the HUD hides and a
    /// centred panel gives the vehicle and crew, the cause line from Core's chain (one wording per cause, the bus's cause named), the key numbers,
    /// and the ways on — the newest checkpoint, the launch (<c>F10</c>) and the hall. Built once each time it opens.
    /// </summary>
    public sealed class CrewLostPresenter : IFramePresenter, IDisposable
    {
        readonly SystemsHudView _view;
        readonly ICrewLostModel _model;
        readonly IRevertCommands _reverts;
        readonly ISessionCommands _session;
        readonly IBodyCatalog _bodies;
        readonly IUnitFormatter _format;
        readonly FormattedValue _a = new FormattedValue(), _b = new FormattedValue(), _c = new FormattedValue();
        bool _bound, _shown;
        int _serial = -1;

        public CrewLostPresenter(SystemsHudView view, ICrewLostModel model, IRevertCommands reverts, ISessionCommands session, IBodyCatalog bodies,
            IUnitFormatter format)
        {
            _view = view;
            _model = model;
            _reverts = reverts;
            _session = session;
            _bodies = bodies;
            _format = format;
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
                _view.CrewLostCheckpointClicked += RevertToCheckpoint;
                _view.CrewLostLaunchClicked += RevertToLaunch;
                _view.CrewLostHallClicked += ReturnToHall;
            }

            if (_model.Shown == _shown && _model.Serial == _serial)
            {
                return;
            }

            _shown = _model.Shown;
            _serial = _model.Serial;
            if (!_shown)
            {
                _view.SetCrewLost(null, null, null, null);
                return;
            }

            _view.SetCrewLost(_model.VehicleName + " · capsule, " + _model.Crew + " crew", Cause(), Numbers(), CheckpointButton());
        }

        public void Dispose()
        {
            if (_bound)
            {
                _view.CrewLostCheckpointClicked -= RevertToCheckpoint;
                _view.CrewLostLaunchClicked -= RevertToLaunch;
                _view.CrewLostHallClicked -= ReturnToHall;
            }
        }

        /// <summary>
        /// §6.4's cause lines: <c>Cabin CO2 reached 8.0 kPa at T+ 18h 09m - removal stopped when the bus failed at T+ 5h 33m; the solar wings were stowed</c>,
        /// <c>Cabin CO2 reached 8.0 kPa - LiOH ran out at T+ …; nothing removed CO2 for 12h 36m</c>, <c>Cabin oxygen fell to 10 kPa - the oxygen supply ran
        /// out at T+ …</c>, <c>Three days without water - the supply ran out at T+ …</c>.
        /// </summary>
        string Cause()
        {
            switch (_model.Cause)
            {
                case CrewLossCause.CarbonDioxide:
                    _format.PartialPressure(_model.CarbonDioxideLimit, _a);
                    if (_model.RemovalCause == 0 && !double.IsNaN(_model.BusDeadAt))
                    {
                        return "Cabin CO2 reached " + AlertText.WithUnit(_a) + " at " + Met(_model.LostAt, _b) + " - removal stopped when the bus failed at "
                               + Met(_model.BusDeadAt, _c) + "; " + BusCause(_model.BusCause);
                    }

                    _format.TimeToShort(_model.LostAt - _model.SupplyOutAt, _c);
                    return "Cabin CO2 reached " + AlertText.WithUnit(_a) + " - LiOH ran out at " + Met(_model.SupplyOutAt, _b) + "; nothing removed CO2 for " + _c.Text;
                case CrewLossCause.Hypoxia:
                    _format.PartialPressure(_model.OxygenLimit, _a);
                    return "Cabin oxygen fell to " + AlertText.WithUnit(_a) + " - the oxygen supply ran out at " + Met(_model.SupplyOutAt, _b);
                case CrewLossCause.Dehydration:
                    _format.TimeToShort(_model.WaterLimit, _a);
                    return _a.Text + " without water - the supply ran out at " + Met(_model.SupplyOutAt, _b);
                default:
                    return "The crew was lost at " + Met(_model.LostAt, _b);
            }
        }

        /// <summary><c>BUS DEAD  T+ 5h 33m      CO2 8.0 kPa (limit)</c> — the facts the cause rests on.</summary>
        string Numbers()
        {
            string bus = double.IsNaN(_model.BusDeadAt) ? string.Empty : "BUS DEAD " + Met(_model.BusDeadAt, _b) + "   ·   ";
            switch (_model.Cause)
            {
                case CrewLossCause.CarbonDioxide:
                    _format.PartialPressure(_model.CarbonDioxideLimit, _a);
                    return bus + "CO2 " + AlertText.WithUnit(_a) + " (limit)   ·   LOST " + Met(_model.LostAt, _c);
                case CrewLossCause.Hypoxia:
                    _format.PartialPressure(_model.OxygenLimit, _a);
                    return bus + "O2 " + AlertText.WithUnit(_a) + " (limit)   ·   LOST " + Met(_model.LostAt, _c);
                default:
                    return bus + "LOST " + Met(_model.LostAt, _c);
            }
        }

        static string BusCause(PowerShortfall cause)
        {
            switch (cause)
            {
                case PowerShortfall.WingsStowed: return "the solar wings were stowed";
                case PowerShortfall.WingsEdgeOn: return "the wings were edge-on to the Sun";
                case PowerShortfall.LoadAboveGeneration: return "load exceeded generation";
                case PowerShortfall.BatteryAlone: return "the capsule was on its battery alone";
                default: return "the battery ran down";
            }
        }

        /// <summary><c>T+ 18h 09m</c>: mission time in the time-to family's short form.</summary>
        string Met(double time, FormattedValue into)
        {
            _format.TimeToShort(time - _model.LaunchTime, into);
            return "T+ " + into.Text;
        }

        string CheckpointButton()
        {
            if (!_model.TryGetCheckpoint(out Checkpoint checkpoint))
            {
                return null;
            }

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
}
