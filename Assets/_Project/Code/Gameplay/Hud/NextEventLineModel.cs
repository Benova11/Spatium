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
        /// The phase's facts (S6 UX gate SF4; re-run C1, C2): ASCENT's guidance time-to-go (Core's status: <see cref="ProgramStatusKind.Ascending"/>,
        /// <see cref="ProgramStatusKind.Climbing"/>; none once cut off), DESCENT engaged and its time to touchdown (the landing model's, Core's
        /// rule), the next packed parachute set's barometric altitude, the canopy's time to the ground (the entry model's, Core's chute model), a
        /// planned burn executing and its time left (the BURN read-out), landed on a surface or down after an entry, and the stop clause's grace
        /// after the planned event (HUD tunable, one home).
        /// </summary>
        PhaseAhead Phase(in ProgramStatus program)
        {
            bool guided = (program.Kind == ProgramStatusKind.Ascending || program.Kind == ProgramStatusKind.Climbing)
                          && program.Phase != ProgramPhase.AscentCutOff;
            double toGo = guided ? program.Value1 : double.NaN;
            bool descent = program.IsEngaged(FlightProgramId.Descent);
            BurnReadout burn = _planning.Burn;
            // A plan node's burn in progress: EXEC reports it firing, or flown by hand past ignition with the engine lit and the burn sensed.
            bool burning = !descent && burn.HasNode && (burn.IsFiring || (burn.IsSensed && burn.TimeToIgnition <= 0 && _hud.Thrust > 0));
            bool afterEntry = _entry.Down && _entry.Column == HudColumn.Entry;
            return new PhaseAhead(toGo, descent, NextChuteAltitude(), _hud.Altitude, afterEntry, _settings.PhaseEndGrace, _landing.TouchdownIn,
                _entry.CanopyTimeToGround, burning, burning ? burn.TimeLeft : double.NaN, _entry.Down && !afterEntry);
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
