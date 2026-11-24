using NUnit.Framework;
using Spatium.Core.Flight;
using Spatium.UI.Formatting;
using Spatium.UI.Hud;

namespace Spatium.Tests.EditMode.UI
{
    /// <summary>
    /// The flight computer's words (planning UX §6.1–§6.2): Core's refusal and status ids become the spec's sentences with their own
    /// numbers in the right places, and the residual quotes EXEC's report.
    /// </summary>
    public sealed class ProgramTextTests
    {
        static readonly UnitFormatter Format = new UnitFormatter();

        static string Value(System.Func<FormattedValue, bool> format)
        {
            var value = new FormattedValue();
            format(value);
            return value.Unit.Length > 0 ? value.Text + "\u00A0" + value.Unit : value.Text;
        }

        [Test]
        public void Refusals_name_the_failing_condition_with_its_numbers_and_body()
        {
            var text = new ProgramText(Format);

            string periapsis = text.Refused(FlightProgramId.Descent, ProgramRefusalKind.PeriapsisTooHigh, 98_000.0, 30_000.0, -1, "Moon");
            Assert.That(periapsis, Is.EqualTo("DESCENT unavailable - periapsis " + Value(v => Format.Kilometres(98_000.0, v)) + " above datum (Moon); lower it below "
                                              + Value(v => Format.Kilometres(30_000.0, v))));

            string thrust = text.Refused(FlightProgramId.Descent, ProgramRefusalKind.ThrustToWeightLow, 1.12, 1.3, -1, "Moon");
            StringAssert.StartsWith("DESCENT unavailable - T/W " + Value(v => Format.Ratio(1.12, v)) + " (Moon)", thrust);
            StringAssert.EndsWith(Value(v => Format.Ratio(1.3, v)) + " needed", thrust);

            Assert.That(text.Refused(FlightProgramId.Execute, ProgramRefusalKind.NoManoeuvre, double.NaN, double.NaN, -1, "Earth"),
                Is.EqualTo("EXEC unavailable - no manoeuvre planned"));
            Assert.That(text.Refused(FlightProgramId.Execute, ProgramRefusalKind.ManoeuvreInPast, double.NaN, double.NaN, 0, "Earth"),
                Is.EqualTo("EXEC unavailable - manoeuvre 1 is in the past"), "index 0 is manoeuvre 1");
        }

        [Test]
        public void Status_lines_quote_the_kind_s_numbers()
        {
            var text = new ProgramText(Format);
            var pdi = ProgramStatus.Running(FlightProgramId.Descent, ProgramState.Armed, ProgramPhase.DescentArmed, ProgramStatusKind.PdiIn, 252.0, 412_000.0,
                double.NaN, -1);
            Assert.That(text.Status(in pdi), Is.True);
            Assert.That(text.StatusText, Is.EqualTo("PDI in " + Value(v => Format.TimeTo(252.0, v)) + " · site " + Value(v => Format.Distance(412_000.0, v))));
            Assert.That(text.Status(in pdi), Is.False, "same values: no new string");

            var rod = ProgramStatus.Running(FlightProgramId.Descent, ProgramState.Active, ProgramPhase.DescentTerminal, ProgramStatusKind.RateOfDescent, -1.0,
                120.0, double.NaN, -1);
            text.Status(in rod);
            StringAssert.StartsWith("ROD " + Value(v => Format.SignedSpeed(-1.0, v)), text.StatusText);
        }

        [Test]
        public void Exec_completion_quotes_the_residual_from_the_report()
        {
            var text = new ProgramText(Format);
            // EXEC's report: Value1 the remaining Δv along the burn, Value2 the residual's magnitude.
            string line = text.Ended(FlightProgramId.Execute, ProgramOutcome.Completed, -0.004, 0.0018, "Earth");
            Assert.That(line, Is.EqualTo("Manoeuvre complete - residual " + Value(v => Format.DeltaV(0.0018, v))));
        }
    
        [Test]
        public void Takeover_note_words_the_inputs_core_passes_to_the_program_with_descent_s_trim_step()
        {
            var notes = new TakeoverNotes(ProgramTakeoverRules.Default, DescentSettings.Default, Format);
            Assert.That(notes.Note(FlightProgramId.Execute, ProgramPhase.ExecStage), Is.EqualTo("SPACE stages and the program continues; other flight keys take over"));
            Assert.That(notes.Note(FlightProgramId.Descent, ProgramPhase.DescentTerminal),
                Is.EqualTo("Throttle keys trim the descent rate ±" + Value(v => Format.Speed(DescentSettings.Default.Terminal.TrimStep, v))
                           + " per press; other flight keys take over"));
            Assert.That(notes.Note(FlightProgramId.Execute, ProgramPhase.ExecBurn), Is.Empty, "every flight key takes over: nothing to add");

            // The rule, not the phase, decides: with no exceptions TERMINAL's throttle keys take over like the rest.
            var strict = new TakeoverNotes(new ProgramTakeoverRules(new ProgramTakeoverRule[0]), DescentSettings.Default, Format);
            Assert.That(strict.Note(FlightProgramId.Descent, ProgramPhase.DescentTerminal), Is.Empty);
            Assert.That(strict.Note(FlightProgramId.Descent, ProgramPhase.DescentApproach), Is.EqualTo("Arrows move the site; flight keys take over"));
        }
    }
}
