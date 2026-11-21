using Spatium.Core.Flight;
using Spatium.Core.Simulation;
using Spatium.Gameplay.Hud;
using Spatium.Gameplay.Map;
using Spatium.Gameplay.Session;
using Spatium.Services.Input;

namespace Spatium.Gameplay.Flight
{
    /// <summary>
    /// Landing-site redesignation by keys (planning UX §7.5, §9): in the flight view, while DESCENT is in APPROACH, an arrow moves the
    /// site 100 m downrange (up/down) or crossrange (left/right), <c>Alt</c> 500 m, through Core's <see cref="IDescentCommands"/>
    /// (Core decides reach and floor); a refusal goes to the alert line with its numbers. On the map the arrows nudge nodes instead.
    /// </summary>
    public sealed class RedesignationPresenter : IFramePresenter, ISiteRedesignation
    {
        readonly IFlightInput _input;
        readonly IViewMode _view;
        readonly IUniverseReader _universe;
        readonly ILandingHudModel _landing;
        readonly IDescentCommands _descent;
        readonly IAlertSink _alerts;
        readonly FlightControlSettings _settings;

        public RedesignationPresenter(IFlightInput input, IViewMode view, IUniverseReader universe, ILandingHudModel landing, IDescentCommands descent,
            IAlertSink alerts, FlightControlSettings settings)
        {
            _input = input;
            _view = view;
            _universe = universe;
            _landing = landing;
            _descent = descent;
            _alerts = alerts;
            _settings = settings;
        }

        public RedesignationResult Last { get; private set; }

        public void Present(float frameSeconds)
        {
            FlightInputFrame input = _input.Read();
            if (_view.MapOpen || (input.RedesignateDownrange == 0 && input.RedesignateCrossrange == 0) || _landing.DescentPhase == ProgramPhase.None)
            {
                return;
            }

            double step = input.Coarse ? _settings.RedesignationCoarseStep : _settings.RedesignationStep;
            Redesignate(input.RedesignateDownrange * step, input.RedesignateCrossrange * step);
        }

        public RedesignationResult Redesignate(double downrange, double crossrange)
        {
            Last = _descent.Redesignate(_universe.ActiveVehicleId, downrange, crossrange);
            if (Last.Outcome != RedesignationOutcome.Moved)
            {
                _alerts.Raise(AlertKind.Redesignation, AlertLevel.Advisory, string.Empty, string.Empty, Last.Requested, Last.Reachable, (int)Last.Outcome);
            }

            return Last;
        }
    }
}
