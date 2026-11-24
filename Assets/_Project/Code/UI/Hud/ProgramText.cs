using Spatium.Core.Flight;
using Spatium.Core.Math;
using Spatium.UI.Formatting;

namespace Spatium.UI.Hud
{
    /// <summary>
    /// The flight computer's words (planning UX §6, §4.4, §7.6; HUD §10): the one table that turns Core's stable program, phase,
    /// outcome and refusal ids and their numbers into text — the PROG chip and the alert line. A new id gets its words here.
    /// </summary>
    public sealed class ProgramText
    {
        readonly IUnitFormatter _format;
        readonly FormattedValue _first = new FormattedValue();
        readonly FormattedValue _second = new FormattedValue();
        readonly FormattedValue _third = new FormattedValue();
        readonly System.Text.StringBuilder _compose = new System.Text.StringBuilder(96);
        ProgramStatusKind _lastKind = (ProgramStatusKind)(-1);
        long _lastBankKey = long.MinValue + 1;
        string _lastDrop;

        /// <summary>The stage the next SPACE drops, by its label (<c>S11 RETURN</c>, gate S1) — the PREP line names it; empty when none.</summary>
        public string DropLabel { get; set; } = string.Empty;

        /// <summary>
        /// The burn's time left, s — the BURN block's (the burn read-out's staged estimate, <c>BurnReadout.TimeLeft</c>; UX gate S6 blocker 5:
        /// one figure for both blocks); NaN when unknown. The BURNING line quotes it.
        /// </summary>
        public double BurnTimeLeft { get; set; } = double.NaN;

        public ProgramText(IUnitFormatter format)
        {
            _format = format;
        }

        /// <summary>The program's word on the PROG chip.</summary>
        public static string Word(FlightProgramId program)
        {
            switch (program)
            {
                case FlightProgramId.Ascent: return "ASCENT";
                case FlightProgramId.Execute: return "EXEC";
                case FlightProgramId.Descent: return "DESCENT";
                case FlightProgramId.SurfaceAscent: return "ASCENT";
                case FlightProgramId.Entry: return "ENTRY";
                default: return "PROG";
            }
        }

        /// <summary>The phase's word (UX §6.1 phase row).</summary>
        public static string PhaseWord(ProgramPhase phase)
        {
            switch (phase)
            {
                case ProgramPhase.AscentPad: return "PAD";
                case ProgramPhase.AscentGravityTurn: return "TURN";
                case ProgramPhase.AscentGuided: return "GUIDED";
                case ProgramPhase.AscentCutOff: return "CUT-OFF";
                case ProgramPhase.ExecOrient: return "ORIENT";
                case ProgramPhase.ExecWait: return "WAIT";
                case ProgramPhase.ExecSettle: return "SETTLE";
                case ProgramPhase.ExecBurn: return "BURN";
                case ProgramPhase.ExecStage: return "STAGE";
                case ProgramPhase.ExecTrim: return "TRIM";
                case ProgramPhase.ExecCutOff: return "CUT-OFF";
                case ProgramPhase.DescentArmed: return "ARMED";
                case ProgramPhase.DescentBraking: return "BRAKING";
                case ProgramPhase.DescentApproach: return "APPROACH";
                case ProgramPhase.DescentTerminal: return "TERMINAL";
                case ProgramPhase.DescentContact: return "CONTACT";
                case ProgramPhase.DescentLanded: return "LANDED";
                // UX return-and-entry §6.2, §9.3.
                case ProgramPhase.SurfaceLiftOff: return "LIFT-OFF";
                case ProgramPhase.SurfaceRise: return "RISE";
                case ProgramPhase.SurfacePitch: return "PITCH";
                case ProgramPhase.SurfaceGuided: return "GUIDED";
                case ProgramPhase.SurfaceCutOff: return "CUT-OFF";
                case ProgramPhase.EntryPrep: return "PREP";
                case ProgramPhase.EntryArmed: return "ARMED";
                case ProgramPhase.EntryCapture: return "CAPTURE";
                case ProgramPhase.EntryGuided: return "GUIDED";
                case ProgramPhase.EntryFinal: return "FINAL";
                case ProgramPhase.EntryChutes: return "CHUTES";
                case ProgramPhase.EntrySplashdown: return "SPLASHDOWN";
                default: return string.Empty;
            }
        }

        /// <summary>
        /// The PROGRAM block's header word: the state, except that ENTRY's PREP says PREP (gate S1: the header shows the phase it is in, not
        /// `ARMED` above a `[PREP]` phase row).
        /// </summary>
        public static string HeaderWord(ProgramState state, ProgramPhase phase) =>
            state == ProgramState.Armed && phase == ProgramPhase.EntryPrep ? PhaseWord(phase) : StateWord(state);

        /// <summary>The PROGRAM block's state word (UX §12 <c>fc.active.state</c>).</summary>
        public static string StateWord(ProgramState state)
        {
            switch (state)
            {
                case ProgramState.Armed: return "ARMED";
                case ProgramState.Active: return "ACTIVE";
                case ProgramState.Hold: return "HOLD";
                case ProgramState.Done: return "DONE";
                case ProgramState.Refused: return "REFUSED";
                default: return "OFF";
            }
        }

        /// <summary>The note after a pilot's take-over (UX §6.2 "Disengage"): who flies, and how to give it back.</summary>
        public static string TookOver(FlightProgramId program) => "Pilot took over - G re-engages " + Word(program);

        /// <summary>
        /// The running program's status line (UX §6.1 third row) from Core's status kind and numbers, e.g. <c>PDI in 4m 12s · site 412 km</c>.
        /// Updates <see cref="StatusText"/>; true when it changed (formatted values at display precision).
        /// </summary>
        public bool Status(in ProgramStatus status) => Status(in status, string.Empty);

        /// <summary>
        /// As <see cref="Status(in ProgramStatus)"/>, naming the stage a lift-off leaves on the ground (<paramref name="leaving"/>, e.g.
        /// <c>S9 DESCENT</c>; gate B5: <c>releasing S9 DESCENT at T/W 1.20</c>).
        /// </summary>
        public bool Status(in ProgramStatus status, string leaving)
        {
            bool changed = status.Kind != _lastKind || !string.Equals(leaving, _lastLeaving, System.StringComparison.Ordinal);
            _lastLeaving = leaving;
            _lastKind = status.Kind;
            switch (status.Kind)
            {
                case ProgramStatusKind.Orienting:
                    changed |= _format.Degrees(status.Value1, _first) | _format.TimeTo(status.Value2, _second);
                    if (changed) StatusText = Compose().Append("ERR ").Append(AlertText.WithUnit(_first)).Append(" · IGN in ").Append(_second.Text).ToString();
                    break;
                case ProgramStatusKind.IgnitionIn:
                    changed |= _format.TimeTo(status.Value1, _first) | _format.DeltaV(status.Value2, _second) | _format.Degrees(status.Value3, _third);
                    if (changed)
                    {
                        StatusText = Compose().Append("IGN in ").Append(_first.Text).Append(" · dv ").Append(AlertText.WithUnit(_second))
                            .Append(" · ERR ").Append(AlertText.WithUnit(_third)).ToString();
                    }

                    break;
                case ProgramStatusKind.Burning:
                    changed |= _format.DeltaV(status.Value1, _first) | _format.TimeTo(BurnTimeLeft, _second) | _format.Degrees(status.Value3, _third);
                    if (changed)
                    {
                        StatusText = Compose().Append("rem ").Append(AlertText.WithUnit(_first)).Append(" · ").Append(_second.Text)
                            .Append(" left · ERR ").Append(AlertText.WithUnit(_third)).ToString();
                    }

                    break;
                case ProgramStatusKind.StageToContinue:
                    changed |= _format.DeltaV(status.Value1, _first);
                    // Gate S11: the stage prompt alone says what SPACE does; the program block only says why it waits.
                    if (changed) StatusText = Compose().Append("waiting for the stage - EXEC continues after it · rem ").Append(AlertText.WithUnit(_first)).ToString();
                    break;
                case ProgramStatusKind.BrakingMargin:
                    // UX return-and-entry §16: the guidance margin in BRAKING (HVR shows from APPROACH on).
                    changed |= _format.DeltaV(status.Value1, _first) | _format.Percent(status.Value2, _second);
                    if (changed)
                    {
                        string sign = status.Value1 >= 0 ? "+" : string.Empty;
                        StatusText = Compose().Append("dv margin ").Append(sign).Append(AlertText.WithUnit(_first)).Append(" · throttle ")
                            .Append(AlertText.WithUnit(_second)).ToString();
                    }

                    break;
                case ProgramStatusKind.PdiIn:
                    changed |= _format.TimeTo(status.Value1, _first) | _format.Distance(status.Value2, _second);
                    if (changed) StatusText = Compose().Append("PDI in ").Append(_first.Text).Append(" · site ").Append(AlertText.WithUnit(_second)).ToString();
                    break;
                case ProgramStatusKind.SiteAhead:
                    changed |= _format.Distance(status.Value1, _first) | _format.TimeTo(status.Value2, _second) | _format.TimeTo(status.Value3, _third);
                    if (changed)
                    {
                        StatusText = Compose().Append("site ").Append(AlertText.WithUnit(_first)).Append(" ahead · gate in ").Append(_second.Text)
                            .Append(" · HVR ").Append(_third.Text).ToString();
                    }

                    break;
                case ProgramStatusKind.RateOfDescent:
                    changed |= _format.SignedSpeed(status.Value1, _first) | _format.Distance(status.Value2, _second);
                    if (changed) StatusText = Compose().Append("ROD ").Append(AlertText.WithUnit(_first)).Append(" · RDR ").Append(AlertText.WithUnit(_second)).ToString();
                    break;
                case ProgramStatusKind.Contact:
                    changed |= _format.Speed(status.Value1, _first);
                    if (changed) StatusText = Compose().Append("CONTACT · sink ").Append(AlertText.WithUnit(_first)).ToString();
                    break;
                case ProgramStatusKind.Ascending:
                    changed |= _format.TimeTo(status.Value1, _first);
                    if (changed) StatusText = double.IsNaN(status.Value1) ? "open loop" : "guided · to go " + _first.Text;
                    break;
                case ProgramStatusKind.LiftOff:
                    // UX return-and-entry §6.2: the release waits for the departing stage's thrust to lift what it leaves.
                    changed |= _format.Ratio(status.Value1, _first) | _format.Ratio(status.Value2, _second);
                    if (changed)
                    {
                        StatusText = status.Index < 0
                            ? "lift-off: igniting - release at T/W " + _second.Text
                            : string.IsNullOrEmpty(leaving)
                                ? Compose().Append("lift-off: T/W ").Append(_first.Text).Append(" · release at ").Append(_second.Text).ToString()
                                : Compose().Append("releasing ").Append(leaving).Append(" at T/W ").Append(_second.Text).Append(" · T/W ").Append(_first.Text).ToString();
                    }

                    break;
                case ProgramStatusKind.Climbing:
                    // UX §6.1, gate S9: `ORBIT in 2m 52s · togo 1 290 m/s` and the target `15 x 100 km (Moon)`; no datum altitude (it read
                    // `ALT −1 913 m` on the Moon) — the altitude block has it.
                    changed |= _format.TimeTo(status.Value1, _first) | _format.DeltaV(status.Value2, _second) | _format.Kilometres(status.Index, _third)
                               | _format.Kilometres(status.Value3, _fourth);
                    if (changed)
                    {
                        AppendClimbing(Compose(), status, leaving);
                    }

                    break;
                case ProgramStatusKind.EntryPrep:
                    // UX §8.1: EI in, and the first checklist step not done.
                    changed |= _format.TimeTo(status.Value1, _first) | status.Index != _lastIndex | !string.Equals(_lastDrop, DropLabel, System.StringComparison.Ordinal);
                    _lastDrop = DropLabel;
                    if (changed) StatusText = "EI in " + _first.Text + " · " + PrepStep((EntryPrepStep)status.Index, DropLabel);
                    break;
                case ProgramStatusKind.EntryFlight:
                    // Gates B7/S6: the bank the program flies in the dial's own words and formatter (`cmd 49 L`, EntryText.Bank, + right);
                    // PRED, XR and RNG have one home, the entry column — not repeated here at another moment's value.
                    // Keyed on the whole degree shown and its side, so the label is formatted only when it changes (no string per frame).
                    long bankKey = double.IsNaN(status.Value2) ? long.MinValue : (long)System.Math.Round(status.Value2 * MathD.RadiansToDegrees);
                    changed |= bankKey != _lastBankKey | status.Index != _lastIndex;
                    _lastBankKey = bankKey;
                    if (changed)
                    {
                        StatusText = Compose().Append("cmd ").Append(EntryText.Bank(status.Value2))
                            .Append(status.Index > 0 ? " · reversal " + status.Index.ToString(System.Globalization.CultureInfo.InvariantCulture) : string.Empty)
                            .ToString();
                    }

                    break;
                case ProgramStatusKind.EntryDescent:
                    changed |= _format.SignedSpeed(status.Value1, _first) | _format.Distance(status.Value2, _second);
                    if (changed) StatusText = Compose().Append("VS ").Append(AlertText.WithUnit(_first)).Append(" · ALT ").Append(AlertText.WithUnit(_second)).ToString();
                    break;
                default:
                    if (changed) StatusText = string.Empty;
                    break;
            }

            _lastIndex = status.Index;
            return changed;
        }

        int _lastIndex = int.MinValue;

        /// <summary>The PREP checklist step's words (UX §8.1).</summary>
        public static string PrepStep(EntryPrepStep step, string stage)
        {
            switch (step)
            {
                case EntryPrepStep.SeparateStage: return "Press SPACE to jettison " + (string.IsNullOrEmpty(stage) ? "the return stage" : stage);
                case EntryPrepStep.ShieldForward: return "turning the heat shield forward";
                case EntryPrepStep.ChutesArmed: return "chutes not armed (Alt+O)";
                default: return "checklist done";
            }
        }

        /// <summary>The last status line built by <see cref="Status"/>.</summary>
        public string StatusText { get; private set; } = string.Empty;

        string _lastLeaving = string.Empty;
        readonly FormattedValue _fourth = new FormattedValue();

        /// <summary>The climbing line: guidance's time and Δv to go (or open loop), then the target orbit and its body.</summary>
        void AppendClimbing(System.Text.StringBuilder text, in ProgramStatus status, string body)
        {
            if (double.IsNaN(status.Value1))
            {
                text.Append("open loop");
            }
            else
            {
                text.Append("ORBIT in ").Append(_first.Text).Append(" · togo ").Append(AlertText.WithUnit(_second));
            }

            text.Append(" · target ").Append(_third.Text).Append(" x ").Append(AlertText.WithUnit(_fourth));
            if (!string.IsNullOrEmpty(body))
            {
                text.Append(" (").Append(body).Append(')');
            }

            StatusText = text.ToString();
        }

        System.Text.StringBuilder Compose()
        {
            _compose.Clear();
            return _compose;
        }

        /// <summary>The PROG chip: the running program and its phase ("EXEC BURN"), or the selection when none runs.</summary>
        public static string Chip(in ProgramStatus status, FlightProgramId selection)
        {
            bool running = status.IsRunning;
            if (!running)
            {
                return Word(selection);
            }

            string phase = PhaseWord(status.Phase);
            return phase.Length == 0 ? Word(status.Program) : Word(status.Program) + " " + phase;
        }

        /// <summary>The alert line when <paramref name="program"/> ended with <paramref name="outcome"/> (numbers from its report).</summary>
        public string Ended(FlightProgramId program, ProgramOutcome outcome, double value1, double value2, string body)
        {
            string name = Word(program);
            switch (outcome)
            {
                case ProgramOutcome.Completed:
                    if (program == FlightProgramId.Execute)
                    {
                        _format.DeltaV(value2, _first);
                        return "Manoeuvre complete - residual " + AlertText.WithUnit(_first);
                    }

                    return name + " program complete";
                case ProgramOutcome.InterruptedByPilot: return name + " program disengaged - manual control";
                case ProgramOutcome.BrokenUp: return name + " program off - the vehicle broke up";
                case ProgramOutcome.PropellantExhausted:
                    _format.DeltaV(value1, _first);
                    return "Propellant exhausted - " + AlertText.WithUnit(_first) + " of the manoeuvre remaining, EXEC off";
                case ProgramOutcome.AttitudeLost:
                    _format.Degrees(value1, _first);
                    return name + " off - attitude lost " + AlertText.WithUnit(_first) + " off the vector, engine cut";
                case ProgramOutcome.IgnitionFailed: return "Ignition failed - the engine did not light, EXEC off";
                case ProgramOutcome.NodeRemoved: return "EXEC off - the manoeuvre left the plan";
                case ProgramOutcome.Landed:
                    _format.Distance(value2, _first);
                    _format.DeltaV(value1, _second);
                    return "Landed " + AlertText.WithUnit(_first) + " from the site - descent used " + AlertText.WithUnit(_second) + " (" + body + ")";
                case ProgramOutcome.LandedHard: return "Hard landing - a touchdown limit was exceeded (" + body + ")";
                case ProgramOutcome.TippedOver: return "Vehicle tipped over on touchdown (" + body + ")";
                case ProgramOutcome.VehicleLost: return name + " program off - vehicle lost";
                case ProgramOutcome.SiteUnreachable: return "Site beyond reach - full thrust cannot make the gate, DESCENT off";
                case ProgramOutcome.GuidanceDidNotConverge: return "Ascent guidance did not converge - program off";
                case ProgramOutcome.InsufficientDeltaV:
                    _format.DeltaV(value1, _first);
                    return "Ascent stages " + AlertText.WithUnit(_first) + " short of orbit - program off";
                case ProgramOutcome.FrameChanged:
                    _format.DeltaV(value1, _first);
                    return "Sphere of influence changed during the burn - engine cut, " + AlertText.WithUnit(_first) + " remaining; re-plan the manoeuvre, EXEC off";
                // UX living-vehicle §5.2: the bus died under the program; the plan stays for a restart.
                case ProgramOutcome.PowerLost: return name + " HALTED - no power · plan kept";
                case ProgramOutcome.SkippedOut:
                    _format.Speed(value1, _first);
                    return "Skipped out at " + AlertText.WithUnit(_first) + " - ENTRY off (" + body + ")";
                default: return name + " program off";
            }
        }

        /// <summary>The refusal line (UX §6.2: "EXEC unavailable - …").</summary>
        public string Refused(FlightProgramId program, ProgramRefusalKind kind, double value1, double value2, int index, string body)
        {
            string head = Word(program) + " unavailable - ";
            switch (kind)
            {
                case ProgramRefusalKind.NoAttitudeControl: return "Programs unavailable - no attitude control";
                case ProgramRefusalKind.NotFlying: return head + "the vehicle is not flying";
                case ProgramRefusalKind.NoAscentProgram: return head + "no ascent program for this vehicle";
                case ProgramRefusalKind.NoManoeuvre: return head + "no manoeuvre planned";
                case ProgramRefusalKind.ManoeuvreInPast: return head + "manoeuvre " + (index + 1) + " is in the past";
                case ProgramRefusalKind.NoIgnitionsLeft: return head + "the burn's engine has no ignitions left";
                case ProgramRefusalKind.ManoeuvreUnreachable: return head + "the path ends before manoeuvre " + (index + 1);
                case ProgramRefusalKind.TooLateToTurn:
                    // UX return-and-entry §4: past engage-by.
                    _format.TimeTo(value1, _first);
                    _format.TimeTo(value2, _second);
                    return head + "turning takes " + _first.Text + ", ignition in " + _second.Text + "; move the node later (=) or burn by hand";
                case ProgramRefusalKind.NotAirless: return head + "an atmosphere (" + body + ")";
                case ProgramRefusalKind.PeriapsisTooHigh:
                    _format.Kilometres(value1, _first);
                    _format.Kilometres(value2, _second);
                    return head + "periapsis " + AlertText.WithUnit(_first) + " above datum (" + body + "); lower it below " + AlertText.WithUnit(_second);
                case ProgramRefusalKind.ThrustToWeightLow:
                    _format.Ratio(value1, _first);
                    _format.Ratio(value2, _second);
                    return head + "T/W " + _first.Text + " (" + body + ") at full throttle; " + _second.Text + " needed";
                case ProgramRefusalKind.MinimumThrottleAboveHover:
                    _format.Percent(value1, _first);
                    _format.Percent(value2, _second);
                    return head + "minimum throttle " + AlertText.WithUnit(_first) + " exceeds hover throttle " + AlertText.WithUnit(_second);
                case ProgramRefusalKind.NoLegs: return head + "no landing legs";
                case ProgramRefusalKind.DeltaVShort:
                    _format.DeltaV(value1, _first);
                    _format.DeltaV(value2, _second);
                    return head + "needs " + AlertText.WithUnit(_first) + ", the stage has " + AlertText.WithUnit(_second);
                case ProgramRefusalKind.NoEngine: return head + "no engine that can fire";
                case ProgramRefusalKind.SiteOnAnotherBody: return head + "the landing site is on another body";
                case ProgramRefusalKind.SiteOutOfReach:
                    _format.Kilometres(value1, _first);
                    _format.Kilometres(value2, _second);
                    return head + "the site is " + AlertText.WithUnit(_first) + " away below the high gate; within " + AlertText.WithUnit(_second) + " needed";
                case ProgramRefusalKind.NotLanded: return head + "the vehicle is not landed";
                case ProgramRefusalKind.NoAscentStage: return head + "no stage lights after the release";
                case ProgramRefusalKind.NoAtmosphere: return head + "no atmosphere to enter (" + body + ")";
                case ProgramRefusalKind.NoEntry: return head + "the path does not reach the entry interface";
                case ProgramRefusalKind.NoHeatShield: return head + "no heat shield aboard";
                default: return head.TrimEnd(' ', '-');
            }
        }
    }
}
