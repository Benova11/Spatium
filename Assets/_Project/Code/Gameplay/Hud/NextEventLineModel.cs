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
        readonly ISystemsReadModel _systems;

        public NextEventLineModel(IPlanningReadModel planning, IFlightHudModel hud, ILandingHudModel landing, IEntryHudModel entry, ISystemsReadModel systems)
        {
            _systems = systems;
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
                _landing.PoweredTouchdown, _entry.TimeToInterface, UnderCanopy(), _landing.RadarAltitude, _landing.VerticalSpeed, Systems());
            Line = NextEventLineRule.Select(in inputs);
        }

        /// <summary>
        /// The systems' times ahead (UX living-vehicle §3): shadow / sunrise and LOS / AOS from the read-outs (aged to now), the next resource
        /// stop for the clause; none on the pad or once lost.
        /// </summary>
        SystemsAhead Systems()
        {
            SystemsRegime regime = _systems.Regime;
            if (!_systems.HasVehicle || regime == SystemsRegime.Pad || regime == SystemsRegime.Lost || regime == SystemsRegime.None)
            {
                return default;
            }

            double age = System.Math.Max(0, _planning.Now - _systems.ReadTime);
            var power = _systems.Power;
            var comms = _systems.Comms;
            bool stop = _systems.HasStop && _systems.Stop.Time > _planning.Now;
            return new SystemsAhead(Ahead(_systems.HasPower, power.ShadowIn, age), Ahead(_systems.HasPower, power.SunriseIn, age), power.ShadowBody,
                Ahead(_systems.HasComms, comms.LosIn, age), Ahead(_systems.HasComms, comms.AosIn, age), comms.Link.Occulter, stop, _systems.Stop);
        }

        /// <summary>A time ahead aged to now; none (NaN) when unknown or beyond the read-out's horizon (+∞).</summary>
        static double Ahead(bool known, double timeLeft, double age)
        {
            double left = timeLeft - age;
            return known && !double.IsInfinity(left) ? left : double.NaN;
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
