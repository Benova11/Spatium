using System.Text;
using Spatium.Gameplay.Hud;
using Spatium.UI.Formatting;

namespace Spatium.UI.Hud
{
    /// <summary>
    /// Words for alerts (UX spec §2.5): the one table that turns an <see cref="AlertKind"/> and its values into the line's
    /// text, each naming the physical cause, unit and body. Rebuilds the string only when the alert or a quoted
    /// (formatted) value changes at display precision; the lines that follow a live value (dynamic pressure, structural
    /// load) are composed in one reused buffer.
    /// </summary>
    public sealed class AlertText
    {
        static readonly string[] LevelWords = { "ADVISORY", "CAUTION", "WARNING" };
        static readonly string[] LevelClasses = { "alert-line--advisory", "alert-line--caution", "alert-line--warning" };

        readonly IUnitFormatter _format;
        readonly FormattedValue _first = new FormattedValue();
        double _lastValue2 = double.NaN;
        readonly FormattedValue _second = new FormattedValue();
        readonly WarpLimitText _warpReason;
        readonly ProgramText _program;
        readonly LandingText _landing;
        readonly EntryAlertText _entry;
        readonly SystemsAlertText _systems;
        readonly StringBuilder _compose = new StringBuilder(96);
        int _serial = -1;

        public AlertText(IUnitFormatter format)
        {
            _format = format;
            _warpReason = new WarpLimitText(format);
            _program = new ProgramText(format);
            _landing = new LandingText(format);
            _entry = new EntryAlertText(format);
            _systems = new SystemsAlertText(format);
        }

        public string Text { get; private set; } = string.Empty;

        public static string LevelWord(AlertLevel level) => LevelWords[(int)level];

        public static string LevelClass(AlertLevel level) => LevelClasses[(int)level];

        /// <summary>The value with the unit the formatter chose ("12.4 km"), joined by a no-break space (S6 UX gate SF10: a row never wraps between a number and its unit); the bare dash when the value is unknown.</summary>
        internal static string WithUnit(FormattedValue value) => value.Unit.Length == 0 ? value.Text : value.Text + "\u00A0" + value.Unit;

        public static int LevelCount => LevelClasses.Length;

        public static string LevelClassAt(int index) => LevelClasses[index];

        /// <summary>Updates <see cref="Text"/> for <paramref name="alert"/>; true when it changed.</summary>
        public bool Update(in HudAlert alert)
        {
            bool changed = alert.Serial != _serial;
            _serial = alert.Serial;
            if (SystemsAlertText.Words(alert.Kind))
            {
                // UX living-vehicle §4, §5: the living vehicle's words.
                changed |= _systems.Changed(in alert);
                if (changed) Text = _systems.Text(in alert);
                return changed;
            }

            switch (alert.Kind)
            {
                case AlertKind.ImpactPredicted:
                    changed |= _format.Kilometres(alert.Value, _first);
                    changed |= _format.TimeTo(alert.Value2, _second);
                    if (changed) Text = "Periapsis " + WithUnit(_first) + " - surface impact in " + _second.Text + " (" + alert.Subject + ")";
                    break;
                case AlertKind.PeriapsisInAtmosphere:
                    changed |= _format.Kilometres(alert.Value, _first);
                    if (changed) Text = "Periapsis " + WithUnit(_first) + " - inside the atmosphere (" + alert.Subject + ")";
                    break;
                case AlertKind.PropellantDepleted:
                    changed |= _format.Thrust(alert.Value, _first);
                    if (changed) Text = alert.Subject + " propellant depleted - thrust " + WithUnit(_first);
                    break;
                case AlertKind.WarpLimited:
                    changed |= _warpReason.Update((Spatium.Core.Simulation.WarpLimitReason)alert.Code, alert.Subject, alert.Value2);
                    if (changed)
                    {
                        string rate = _format.WarpRung(alert.Value);
                        Text = _warpReason.Text.Length == 0 ? "Warp limited to " + rate + "x" : "Warp limited to " + rate + "x - " + _warpReason.Text;
                    }

                    break;
                case AlertKind.ProgramEngaged:
                    if (changed) Text = ProgramText.Word((Spatium.Core.Flight.FlightProgramId)alert.Code) + " program engaged";
                    break;
                case AlertKind.ProgramEnded:
                    if (changed)
                    {
                        Text = _program.Ended((Spatium.Core.Flight.FlightProgramId)(alert.Code / 1000), (Spatium.Core.Flight.ProgramOutcome)(alert.Code % 1000),
                            alert.Value, alert.Value2, alert.Subject);
                    }

                    break;
                case AlertKind.ProgramRefused:
                    if (changed)
                    {
                        int.TryParse(alert.Subject2, out int index);
                        Text = _program.Refused((Spatium.Core.Flight.FlightProgramId)(alert.Code / 1000), (Spatium.Core.Flight.ProgramRefusalKind)(alert.Code % 1000),
                            alert.Value, alert.Value2, index, alert.Subject);
                    }

                    break;
                case AlertKind.AscentEngaged:
                    if (changed) Text = "Ascent program engaged";
                    break;
                case AlertKind.AscentComplete:
                    changed |= _format.Kilometres(alert.Value, _first);
                    changed |= _format.Kilometres(alert.Value2, _second);
                    if (changed) Text = "Ascent program complete - orbit Ap " + WithUnit(_first) + " / Pe " + WithUnit(_second) + " (" + alert.Subject + ")";
                    break;
                case AlertKind.AscentDisengaged:
                    if (changed) Text = "Ascent program disengaged - manual control";
                    break;
                case AlertKind.AscentStagesSpent:
                    changed |= _format.Kilometres(alert.Value, _first);
                    changed |= _format.Kilometres(alert.Value2, _second);
                    if (changed) Text = "Ascent stages spent short of orbit - program off, Ap " + WithUnit(_first) + " / Pe " + WithUnit(_second) + " (" + alert.Subject + ")";
                    break;
                case AlertKind.AscentOrbitMissed:
                    changed |= _format.Kilometres(alert.Value, _first);
                    changed |= _format.Kilometres(alert.Value2, _second);
                    if (changed) Text = "Ascent program missed its orbit - program off, Ap " + WithUnit(_first) + " / Pe " + WithUnit(_second) + " (" + alert.Subject + ")";
                    break;
                case AlertKind.SphereOfInfluenceEntered:
                    if (changed) Text = "Entered " + alert.Subject + " sphere of influence - orbit now relative to " + alert.Subject;
                    break;
                case AlertKind.SphereOfInfluenceLeft:
                    if (changed) Text = "Left " + alert.Subject2 + " sphere of influence - orbit now relative to " + alert.Subject;
                    break;
                case AlertKind.VehicleDestroyed:
                    if (changed) Text = _entry.Loss(in alert);
                    break;
                case AlertKind.AerodynamicLoad:
                    changed |= _format.DynamicPressure(alert.Value, _first);
                    changed |= _format.Degrees(alert.Value2, _second);
                    if (changed)
                    {
                        // Changes with the shown values through max-Q: composed in the reused buffer (one string per change).
                        StringBuilder text = Compose().Append("Dynamic pressure ");
                        AppendWithUnit(text, _first).Append(" - angle of attack ");
                        Text = AppendWithUnit(text, _second).ToString();
                    }

                    break;
                case AlertKind.MaxQPassed:
                    changed |= _format.DynamicPressure(alert.Value, _first);
                    // Gate S3: the entry's peak is not a max-Q (Value2 = 1 when the pass is an entry).
                    changed |= alert.Value2 != _lastValue2;
                    _lastValue2 = alert.Value2;
                    if (changed) Text = alert.Value2 > 0 ? "Peak dynamic pressure " + WithUnit(_first) + " (entry)" : "Max-Q passed - " + WithUnit(_first);
                    break;
                case AlertKind.Jettisoned:
                    if (changed) Text = alert.Subject + " jettisoned";
                    break;
                case AlertKind.EngineShutdown:
                    if (changed) Text = alert.Subject + " engine shut down" + RestartsLeft(alert.Value);
                    break;
                case AlertKind.EngineRelit:
                    if (changed) Text = alert.Subject + " engine relit" + RestartsLeft(alert.Value);
                    break;
                case AlertKind.EngineRestartUnavailable:
                    if (changed) Text = alert.Subject + " engine - no restarts left";
                    break;
                case AlertKind.StructuralLoad:
                    changed |= _format.Percent(alert.Value, _first);
                    changed |= !ReferenceEquals(_subject, alert.Subject) || !ReferenceEquals(_subject2, alert.Subject2);
                    _subject = alert.Subject;
                    _subject2 = alert.Subject2;
                    if (changed)
                    {
                        StringBuilder text = AppendCapitalised(Compose(), alert.Subject2.Length > 0 ? alert.Subject2 : "load").Append(' ');
                        Text = AppendWithUnit(text, _first).Append(" at ").Append(alert.Subject).ToString();
                    }

                    break;
                case AlertKind.StructuralFailure:
                    if (changed) Text = "Structural failure - " + alert.Subject + " (" + alert.Subject2 + ")";
                    break;
                case AlertKind.StopUnsafe:
                    if (alert.Code == LandingAlerts.StopBelowCode)
                    {
                        // Re-run N3: the stop path's own depth below the terrain (the STOP row's figure, unsigned).
                        changed |= _format.Distance(alert.Value, _first);
                        if (changed) Text = "Full thrust stops " + WithUnit(_first) + " below the terrain";
                        break;
                    }

                    changed |= _format.TimeTo(alert.Value, _first);
                    changed |= _format.Speed(alert.Value2, _second);
                    if (changed) Text = "Full thrust cannot stop above the terrain - impact in " + _first.Text + " at " + WithUnit(_second) + " (" + alert.Subject + ")";
                    break;
                case AlertKind.LegsStowed:
                    changed |= _format.Distance(alert.Value, _first);
                    if (changed) Text = "Legs stowed - " + WithUnit(_first) + " above the terrain (" + alert.Subject + ")";
                    break;
                case AlertKind.Tipping:
                    changed |= _format.Degrees(alert.Value, _first);
                    changed |= _format.Degrees(alert.Value2, _second);
                    if (changed) Text = "Vehicle tipping - tilt " + WithUnit(_first) + ", beyond the " + WithUnit(_second) + " tip angle on this slope";
                    break;
                case AlertKind.Touchdown:
                    if (changed) Text = _landing.Touchdown(alert.Code, alert.Value, alert.Value2, alert.Subject2, alert.Subject);
                    break;
                case AlertKind.EngageTooLate:
                    // UX return-and-entry §4.
                    changed |= _format.TimeTo(alert.Value, _first);
                    changed |= _format.TimeTo(alert.Value2, _second);
                    if (changed) Text = "Too late for EXEC to turn in time - " + _first.Text + " needed, " + _second.Text + " to ignition; move the node one orbit later (=)";
                    break;
                case AlertKind.Redesignation:
                    if (changed) Text = _landing.Redesignation(alert.Code, alert.Value, alert.Value2);
                    break;
                case AlertKind.CrewLimitHigh:
                case AlertKind.CrewLimitExceeded:
                case AlertKind.ChuteTorn:
                case AlertKind.MainsNotDeployed:
                case AlertKind.MainsHeld:
                case AlertKind.StageAttached:
                case AlertKind.EnteringStageAttached:
                case AlertKind.ShieldOffAirflow:
                case AlertKind.ChutesDisarmed:
                case AlertKind.SkippedOut:
                case AlertKind.SkipCue:
                case AlertKind.ExitPredicted:
                case AlertKind.Splashdown:
                case AlertKind.EntryOutsideCorridor:
                case AlertKind.ReturnPlanned:
                    // UX return-and-entry §7.4, §8.2, §10.2, §10.3, §12: the entry family's words.
                    changed |= _entry.Changed(in alert);
                    if (changed) Text = _entry.Text(in alert);
                    break;
                case AlertKind.CheckpointRestored:
                    if (changed) Text = "Restored - " + CheckpointText.Moment((Spatium.Core.Simulation.CheckpointKind)alert.Code, (int)alert.Value, alert.Subject);
                    break;
                case AlertKind.FlightLoaded:
                    // Living-vehicle UX §11.2: "Loaded quicksave - T+ 3d 01:49, lunar orbit (Moon)".
                    changed |= _format.MissionClockMinutes(alert.Value, _first);
                    if (changed)
                    {
                        Text = "Loaded " + alert.Subject + " - " + _first.Text + ", " + alert.Subject2 + (alert.Code == 1 ? ". " + SaveText.Migrated : string.Empty);
                    }

                    break;
                case AlertKind.QuickloadArmed:
                    // UX §11.2: "F9 again to load quicksave (T+ 3d 01:49) - 14m of flight since" (the gate-B1 two-press pattern).
                    changed |= _format.MissionClockMinutes(alert.Value, _first);
                    changed |= _format.TimeToShort(alert.Value2, _second);
                    if (changed) Text = "F9 again to load " + alert.Subject + " (" + _first.Text + ") - " + _second.Text + " of flight since";
                    break;
                case AlertKind.QuickloadNone:
                    if (changed) Text = "No save of this flight to load yet - F5 saves it";
                    break;
                case AlertKind.SaveRefused:
                    if (changed) Text = SaveText.Refusal((Spatium.Meta.Saves.SaveRefusal)alert.Code);
                    break;
                case AlertKind.SpeedFrameSwitched:
                    if (changed)
                    {
                        var frame = (SpeedFrame)alert.Code;
                        Text = "Speed and markers now " + SpeedFrameText.Word(frame) + (frame == SpeedFrame.Surface ? " - relative to the surface (" : " - inertial (")
                               + alert.Subject + ")";
                    }

                    break;
            }

            return changed;
        }

        string _subject, _subject2;

        /// <summary>The reused buffer, emptied, for text that changes with a live value.</summary>
        StringBuilder Compose()
        {
            _compose.Clear();
            return _compose;
        }

        /// <summary>Appends the value with the unit the formatter chose (as <see cref="WithUnit"/>, without the intermediate string).</summary>
        static StringBuilder AppendWithUnit(StringBuilder text, FormattedValue value)
        {
            text.Append(value.Text);
            return value.Unit.Length == 0 ? text : text.Append(' ').Append(value.Unit);
        }

        static StringBuilder AppendCapitalised(StringBuilder text, string word) =>
            word.Length == 0 ? text : text.Append(char.ToUpperInvariant(word[0])).Append(word, 1, word.Length - 1);

        /// <summary>" - 3 restarts left", " - 1 restart left", " - no restarts left"; nothing for an engine without a limit.</summary>
        static string RestartsLeft(double count)
        {
            if (count < 0)
            {
                return string.Empty;
            }

            if (count < 1)
            {
                return " - no restarts left";
            }

            return " - " + ((int)count).ToString(System.Globalization.CultureInfo.InvariantCulture) + (count < 2 ? " restart left" : " restarts left");
        }
    }
}
