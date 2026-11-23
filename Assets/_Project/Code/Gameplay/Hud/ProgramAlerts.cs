using Spatium.Core.Flight;

namespace Spatium.Gameplay.Hud
{
    /// <summary>
    /// The flight computer's alert lines on the one board (split from <see cref="AlertFeed"/>, which owns it): ASCENT engaged, complete,
    /// stages spent, orbit missed, disengaged; any other program's engage, ending and refusal — raised once per change of the program's
    /// state, as Core's ids with their numbers.
    /// </summary>
    sealed class ProgramAlerts
    {
        readonly AlertBoard _board;
        readonly IFlightHudModel _model;
        readonly HudSettings _settings;
        bool _ascentEngaged;
        bool _programRunning;
        FlightProgramId _programShown;
        ProgramState _programState;

        public ProgramAlerts(AlertBoard board, IFlightHudModel model, HudSettings settings)
        {
            _board = board;
            _model = model;
            _settings = settings;
        }

        /// <summary>The program and ascent lines, once per frame, before the board selects its current alert.</summary>
        public void Evaluate()
        {
            EvaluateProgram();
            if (_model.AscentEngaged == _ascentEngaged)
            {
                return;
            }

            _ascentEngaged = _model.AscentEngaged;
            _board.ClearKind(AlertKind.AscentEngaged);
            _board.ClearKind(AlertKind.AscentDisengaged);
            _board.ClearKind(AlertKind.AscentComplete);
            _board.ClearKind(AlertKind.AscentStagesSpent);
            _board.ClearKind(AlertKind.AscentOrbitMissed);
            if (_ascentEngaged)
            {
                _board.Raise(AlertKind.AscentEngaged, AlertLevel.Advisory, false, string.Empty, string.Empty, 0, 0, _settings.AdvisorySeconds);
            }
            else if (_model.AscentCompleted)
            {
                // The program finished on its own: quote the orbit it left the vehicle on.
                _board.Raise(AlertKind.AscentComplete, AlertLevel.Advisory, false, _model.ReferenceBodyName, string.Empty,
                    _model.ApoapsisAltitude, _model.PeriapsisAltitude, _settings.AdvisorySeconds);
            }
            else if (_model.Program.Outcome == ProgramOutcome.AscentStagesSpent || _model.Program.Outcome == ProgramOutcome.OrbitMissed)
            {
                // It let go short of its orbit: a caution quoting the orbit the vehicle is left on.
                AlertKind kind = _model.Program.Outcome == ProgramOutcome.AscentStagesSpent ? AlertKind.AscentStagesSpent : AlertKind.AscentOrbitMissed;
                _board.Raise(kind, AlertLevel.Caution, false, _model.ReferenceBodyName, string.Empty, _model.ApoapsisAltitude, _model.PeriapsisAltitude,
                    _settings.CautionSeconds);
            }
            else if (_model.Program.Outcome == ProgramOutcome.InterruptedByPilot || _model.Program.Outcome == ProgramOutcome.None)
            {
                _board.Raise(AlertKind.AscentDisengaged, AlertLevel.Advisory, false, string.Empty, string.Empty, 0, 0, _settings.AdvisorySeconds);
            }
        }

        /// <summary>
        /// The flight computer's other lines (planning UX §6.2, §4.4, §7.6): EXEC/DESCENT engaged, any program's ending the ascent
        /// alerts do not word, and refusals — raised once per change of the program's state, as Core's ids with their numbers.
        /// </summary>
        void EvaluateProgram()
        {
            ProgramStatus status = _model.Program;
            bool running = status.IsRunning;
            FlightProgramId program = status.Program;
            if (running == _programRunning && program == _programShown && status.State == _programState)
            {
                return;
            }

            bool started = running && (!_programRunning || program != _programShown);
            bool ended = !running && (_programRunning || status.State == ProgramState.Refused) && status.State != _programState;
            _programRunning = running;
            _programShown = program;
            _programState = status.State;
            if (started && program != FlightProgramId.Ascent)
            {
                _board.ClearKind(AlertKind.ProgramEnded);
                _board.ClearKind(AlertKind.ProgramRefused);
                _board.Raise(AlertKind.ProgramEngaged, AlertLevel.Advisory, false, string.Empty, string.Empty, 0, 0, _settings.AdvisorySeconds, (int)program);
                return;
            }

            if (!ended)
            {
                return;
            }

            if (status.State == ProgramState.Refused)
            {
                _board.Raise(AlertKind.ProgramRefused, AlertLevel.Advisory, false, _model.ReferenceBodyName, status.Refusal.Index.ToString(),
                    status.Refusal.Value1, status.Refusal.Value2, _settings.AdvisorySeconds, (int)program * 1000 + (int)status.Refusal.Kind);
                return;
            }

            // The ascent's completion, stages-spent and orbit-missed have their own lines (EvaluateAscent); ENTRY's completion is the splashdown or
            // landing report (EntryAlerts, UX §10.3: the message the player sees, S5 T8 — a newer "ENTRY complete" used to outrank it).
            bool ascentWorded = program == FlightProgramId.Ascent && (status.Outcome == ProgramOutcome.Completed
                || status.Outcome == ProgramOutcome.AscentStagesSpent || status.Outcome == ProgramOutcome.OrbitMissed
                || status.Outcome == ProgramOutcome.InterruptedByPilot);
            bool entryWorded = program == FlightProgramId.Entry && status.Outcome == ProgramOutcome.Completed;
            if (!ascentWorded && !entryWorded && status.Outcome != ProgramOutcome.None)
            {
                bool caution = status.Outcome != ProgramOutcome.Completed && status.Outcome != ProgramOutcome.Landed
                               && status.Outcome != ProgramOutcome.InterruptedByPilot;
                _board.Raise(AlertKind.ProgramEnded, caution ? AlertLevel.Caution : AlertLevel.Advisory, false, _model.ReferenceBodyName, string.Empty,
                    status.Report.Value1, status.Report.Value2, caution ? _settings.CautionSeconds : _settings.AdvisorySeconds,
                    (int)program * 1000 + (int)status.Outcome);
            }
        }
    }
}
