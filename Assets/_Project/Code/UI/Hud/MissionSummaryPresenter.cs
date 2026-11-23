using System;
using Spatium.Core.Bodies;
using Spatium.Gameplay.Hud;
using Spatium.Gameplay.Map;
using Spatium.Gameplay.Session;
using Spatium.Services.Input;
using Spatium.UI.Formatting;

namespace Spatium.UI.Hud
{
    /// <summary>
    /// The mission-complete panel (UX return-and-entry §10.4, gate B9): shown while <see cref="IMissionSummaryModel.Shown"/>, its words from
    /// the mission record (<see cref="MissionSummaryText"/>) built once each time it opens; <c>Enter</c> or the button returns to the hall,
    /// <c>M</c> or the button opens the map, <c>Esc</c> closes it (the model's escape layer). No score.
    /// </summary>
    public sealed class MissionSummaryPresenter : IFramePresenter, IDisposable
    {
        readonly EntryHudView _view;
        readonly IMissionSummaryModel _model;
        readonly ISessionInput _input;
        readonly ISessionCommands _session;
        readonly IViewModeCommands _viewMode;
        readonly IBodyCatalog _bodies;
        readonly MissionSummaryText _text;
        bool _bound, _shown;

        public MissionSummaryPresenter(EntryHudView view, IMissionSummaryModel model, ISessionInput input, ISessionCommands session,
            IViewModeCommands viewMode, IUnitFormatter format, IBodyCatalog bodies)
        {
            _view = view;
            _model = model;
            _input = input;
            _session = session;
            _viewMode = viewMode;
            _bodies = bodies;
            _text = new MissionSummaryText(format);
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
                _view.SummaryHallClicked += ReturnToHall;
                _view.SummaryMapClicked += OpenMap;
            }

            bool shown = _model.Shown;
            if (shown != _shown)
            {
                _shown = shown;
                if (shown)
                {
                    _view.SetSummary(_text.Title(_model.Ending), _text.Subtitle(_model.VehicleName, _model.Record.CrewSeats), _text.Body(_model, Name));
                }
                else
                {
                    _view.SetSummary(null, null, null);
                }
            }

            if (shown && _input.Read().Confirm)
            {
                ReturnToHall();
            }
        }

        public void Dispose()
        {
            if (_bound)
            {
                _view.SummaryHallClicked -= ReturnToHall;
                _view.SummaryMapClicked -= OpenMap;
            }
        }

        string Name(BodyId body) => !body.IsNone && _bodies.Contains(body) ? _bodies.Get(body).Name : string.Empty;

        void ReturnToHall()
        {
            if (_session.CameFromAssembly) _session.RevertToAssembly(); else _session.ExitToEntry();
        }

        void OpenMap()
        {
            _model.Dismiss();
            _viewMode.SetMapOpen(true);
        }
    }
}
