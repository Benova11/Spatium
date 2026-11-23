using Spatium.Core.Flight;
using Spatium.Core.Planning;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Planning;
using Spatium.Gameplay.Session;

namespace Spatium.Gameplay.Hud
{
    /// <summary>
    /// The <c>next:</c> line's read model: gathers the frame's facts (Core's next event, thrust, ASCENT, the STOP rule, the entry interface,
    /// the chutes) and asks Core's <see cref="NextEventLineRule"/> — the one rule. Runs after the planning, flight, landing and entry models.
    /// </summary>
    public sealed class NextEventLineModel : IFramePresenter, INextEventLine
    {
        readonly IPlanningReadModel _planning;
        readonly IFlightHudModel _hud;
        readonly ILandingHudModel _landing;
        readonly IEntryHudModel _entry;

        public NextEventLineModel(IPlanningReadModel planning, IFlightHudModel hud, ILandingHudModel landing, IEntryHudModel entry)
        {
            _planning = planning;
            _hud = hud;
            _landing = landing;
            _entry = entry;
        }

        public NextEventLine Line { get; private set; } = NextEventLine.None;

        public void Present(float frameSeconds)
        {
            if (!_hud.HasVehicle || _hud.VehicleLost)
            {
                Line = NextEventLine.None;
                return;
            }

            ProgramStatus program = _hud.Program;
            bool ascent = program.IsEngaged(FlightProgramId.Ascent) || program.IsEngaged(FlightProgramId.SurfaceAscent);
            var inputs = new NextEventLineInputs(_planning.HasNextEvent, _planning.NextEvent, _planning.Now, _hud.Thrust > 0, ascent,
                _landing.PoweredTouchdown, _entry.TimeToInterface, UnderCanopy(), _landing.RadarAltitude, _landing.VerticalSpeed);
            Line = NextEventLineRule.Select(in inputs);
        }

        bool UnderCanopy()
        {
            if (_entry.Down)
            {
                return false;
            }

            var chutes = _entry.Chutes;
            for (int i = 0; i < chutes.Count; i++)
            {
                if (chutes[i].State == ParachuteCanopyState.Reefed || chutes[i].State == ParachuteCanopyState.Full)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
