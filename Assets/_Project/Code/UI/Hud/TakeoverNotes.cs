using System;
using System.Text;
using Spatium.Core.Flight;
using Spatium.UI.Formatting;

namespace Spatium.UI.Hud
{
    /// <summary>
    /// The reference <see cref="ITakeoverNotes"/>: asks Core's take-over rule which <see cref="PilotInputKind"/>s pass to the program in
    /// this program and phase, words each (<see cref="Passes"/>: the one table of those words), and ends with the general rule — "other
    /// flight keys take over". The descent-rate trim quotes DESCENT's own step (<see cref="DescentTerminal.TrimStep"/>). APPROACH's
    /// arrows are not flight input (they redesignate the site through Core's <see cref="IDescentCommands"/>) and lead its note. Builds
    /// a note only when the program or phase changes.
    /// </summary>
    public sealed class TakeoverNotes : ITakeoverNotes
    {
        static readonly PilotInputKind[] Kinds = (PilotInputKind[])Enum.GetValues(typeof(PilotInputKind));

        readonly IProgramTakeoverRules _rules;
        readonly string _trimStep;
        readonly StringBuilder _compose = new StringBuilder(96);
        FlightProgramId _lastProgram = (FlightProgramId)(-1);
        ProgramPhase _lastPhase = (ProgramPhase)(-1);
        string _lastNote = string.Empty;

        public TakeoverNotes(IProgramTakeoverRules rules, DescentSettings descent, IUnitFormatter format)
        {
            _rules = rules;
            var step = new FormattedValue();
            format.Speed(descent.Terminal.TrimStep, step);
            _trimStep = AlertText.WithUnit(step);
        }

        public string Note(FlightProgramId program, ProgramPhase phase)
        {
            if (program != _lastProgram || phase != _lastPhase)
            {
                _lastProgram = program;
                _lastPhase = phase;
                _lastNote = Build(program, phase);
            }

            return _lastNote;
        }

        string Build(FlightProgramId program, ProgramPhase phase)
        {
            _compose.Clear();
            if (phase == ProgramPhase.DescentApproach)
            {
                _compose.Append("Arrows move the site");
            }

            bool passes = false;
            for (int i = 0; i < Kinds.Length; i++)
            {
                if (_rules.Response(program, phase, Kinds[i]) != TakeoverResponse.PassToProgram)
                {
                    continue;
                }

                if (_compose.Length > 0)
                {
                    _compose.Append("; ");
                }

                _compose.Append(Passes(Kinds[i]));
                passes = true;
            }

            if (_compose.Length == 0)
            {
                return string.Empty;
            }

            return _compose.Append(passes ? "; other flight keys take over" : "; flight keys take over").ToString();
        }

        /// <summary>What a key of <paramref name="kind"/> does when the rule passes it to the program (UX §4.3, §7.5).</summary>
        string Passes(PilotInputKind kind)
        {
            switch (kind)
            {
                case PilotInputKind.Rotation: return "Attitude keys go to the program";
                case PilotInputKind.ThrottleRate: return "Throttle keys trim the descent rate ±" + _trimStep + " per press";
                case PilotInputKind.ThrottleFull: return "Z goes to the program";
                case PilotInputKind.ThrottleCut: return "X goes to the program";
                case PilotInputKind.Stage: return "SPACE stages and the program continues";
                case PilotInputKind.Hold: return "Hold keys go to the program";
                case PilotInputKind.ProgramKey: return "G goes to the program";
                default: return kind + " goes to the program";
            }
        }
    }
}
