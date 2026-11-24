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
        readonly HudSettings _settings;

        public NextEventLineModel(IPlanningReadModel planning, IFlightHudModel hud, ILandingHudModel landing, IEntryHudModel entry, ISystemsReadModel systems,
            HudSettings settings)
        {
            _settings = settings;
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
                _landing.PoweredTouchdown, _entry.TimeToInterface, UnderCanopy(), _landing.RadarAltitude, _landing.VerticalSpeed, Systems(),
                Phase(in program));
            Line = NextEventLineRule.Select(in inputs);
        }

        /// <summary>
        /// The phase's facts (S6 UX gate SF4): ASCENT's guidance time-to-go (Core's status: <see cref="ProgramStatusKind.Ascending"/>,
        /// <see cref="ProgramStatusKind.Climbing"/>; none once cut off), DESCENT engaged, the next packed parachute set's barometric altitude,
        /// down after an entry, and the stop clause's grace after a phase's end (HUD tunable, one home).
        /// </summary>
        PhaseAhead Phase(in ProgramStatus program)
        {
            bool guided = (program.Kind == ProgramStatusKind.Ascending || program.Kind == ProgramStatusKind.Climbing)
                          && program.Phase != ProgramPhase.AscentCutOff;
            double toGo = guided ? program.Value1 : double.NaN;
            return new PhaseAhead(toGo, program.IsEngaged(FlightProgramId.Descent), NextChuteAltitude(), _hud.Altitude, _entry.Down,
                _settings.PhaseEndGrace);
        }

        /// <summary>The first packed parachute set's barometric deploy altitude, m; NaN with none packed.</summary>
        double NextChuteAltitude()
        {
            var chutes = _entry.Chutes;
            int order = int.MaxValue;
            double altitude = double.NaN;
            for (int i = 0; i < chutes.Count; i++)
            {
                if (chutes[i].State == ParachuteCanopyState.Packed && chutes[i].Order < order)
                {
                    order = chutes[i].Order;
                    altitude = chutes[i].AutoDeployAltitude;
                }
            }

            return altitude;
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
