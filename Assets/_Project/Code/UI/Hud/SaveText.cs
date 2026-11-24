using System.Globalization;
using Spatium.Core.Simulation;
using Spatium.Meta.Saves;

namespace Spatium.UI.Hud
{
    /// <summary>
    /// The saves' words (living-vehicle UX §11; S6 T6b), the one table: a save's kind, its name (the player's, <c>quicksave</c>, or an
    /// autosave's moment), its situation, its compatibility tag, the load failures exactly as §11.4 has them, the refusals and the questions.
    /// Numbers through the one formatter (the callers pass formatted text).
    /// </summary>
    public static class SaveText
    {
        public const string NoSaves = "No saves yet. F5 saves the flight; the game saves at its milestones.";
        public const string NoSavesThisFlight = "No saves of this flight yet. F5 saves it.";
        public const string Footer = "Saves are kept on disk.";
        public const string LeaveWithoutSavingButton = "LEAVE WITHOUT SAVING";
        public const string StayButton = "STAY";
        public static readonly string NameInvalid = "Name the save: 1 to " + SaveSlotPolicy.MaxNameLength.ToString(CultureInfo.InvariantCulture) + " characters.";
        public const string MacFunctionKeys = "On a Mac laptop, hold fn for the F-keys (F5, F9, F10).";

        public static string Kind(SaveEntry entry)
        {
            if (entry.Compatibility == SaveCompatibility.Damaged)
            {
                return "—";
            }

            switch (entry.Kind)
            {
                case SaveSlotKind.Quick: return "QUICK";
                case SaveSlotKind.Auto: return "AUTO";
                default: return "NAMED";
            }
        }

        /// <summary>The name shown: the player's, <c>quicksave</c>, or the autosave's moment with its body (<c>entry prep (Earth)</c>).</summary>
        public static string Name(SaveEntry entry, string body)
        {
            if (entry.Compatibility == SaveCompatibility.Damaged)
            {
                return "damaged file";
            }

            if (entry.Kind != SaveSlotKind.Auto)
            {
                return entry.Name;
            }

            return Moment(entry.Moment, AutosaveMoments.IndexOf(entry.Name), string.Empty) + (body.Length > 0 && entry.Moment != AutosaveMoment.Periodic
                && entry.Moment != AutosaveMoment.LeavingFlight ? " (" + body + ")" : string.Empty);
        }

        /// <summary>An autosave's moment: a checkpoint's words (<see cref="CheckpointText"/>), the periodic and the leaving ones.</summary>
        public static string Moment(AutosaveMoment moment, int index, string body)
        {
            if (AutosaveMoments.TryKindOf(moment, out CheckpointKind kind))
            {
                return CheckpointText.Moment(kind, index, body);
            }

            return moment == AutosaveMoment.LeavingFlight ? "exit autosave" : moment == AutosaveMoment.Periodic ? "periodic autosave" : "autosave";
        }

        /// <summary>
        /// The situation (UX §11.3): <c>Orbit 108 x 112 km (Moon)</c>, <c>Landed (Moon)</c>, <c>Escape (Earth)</c>. <paramref name="periapsis"/> and
        /// <paramref name="apoapsis"/> are formatted kilometres (with their unit) or empty.
        /// </summary>
        public static string Situation(SaveSituationKind kind, string body, string periapsis, string apoapsis)
        {
            string at = body.Length > 0 ? " (" + body + ")" : string.Empty;
            switch (kind)
            {
                case SaveSituationKind.OnPad: return "On the pad" + at;
                case SaveSituationKind.Orbit: return "Orbit " + periapsis + " x " + apoapsis + at;
                case SaveSituationKind.Suborbital: return "Suborbital, Ap " + apoapsis + at;
                case SaveSituationKind.Escape: return "Leaving" + at;
                case SaveSituationKind.InFlight: return "In flight" + at;
                case SaveSituationKind.Landed: return "Landed" + at;
                case SaveSituationKind.Splashed: return "Splashed down" + at;
                case SaveSituationKind.Lost: return "Vehicle lost" + at;
                default: return "—";
            }
        }

        /// <summary>The list's compatibility tag (UX §11.4): empty for an identical build.</summary>
        public static string Tag(SaveCompatibility compatibility)
        {
            switch (compatibility)
            {
                case SaveCompatibility.OtherBuild: return "other build";
                case SaveCompatibility.NewerBuild: return "newer version";
                case SaveCompatibility.Damaged: return "damaged";
                default: return string.Empty;
            }
        }

        /// <summary>The other-build hover (UX §11.4).</summary>
        public static string TagHover(SaveEntry entry) => entry.Compatibility == SaveCompatibility.OtherBuild
            ? "Made by build " + entry.Header.Build + " (" + entry.Header.Platform + "). Continues, but not step-for-step identically."
            : string.Empty;

        /// <summary>The detail line under the list: <c>LV-9 · 2 crew · 2031-03-29 03:04 UTC · build 0.5.2</c>.</summary>
        public static string Detail(SaveEntry entry, string utc)
        {
            if (entry.Compatibility == SaveCompatibility.Damaged)
            {
                return entry.SlotId + " · could not be read";
            }

            string crew = entry.Crew > 0 ? " · " + entry.Crew.ToString(CultureInfo.InvariantCulture) + " crew" : " · uncrewed";
            return entry.VehicleName + crew + (utc.Length > 0 ? " · " + utc : string.Empty) + " · build " + entry.Header.Build;
        }

        // ------------------------------------------------------------------ load failures (UX §11.4, exact)

        public const string NewerFormat = "This save was made by a newer version of Spatium. It cannot be loaded here.";
        public const string Damaged = "This save could not be read - the file is damaged. Other saves are not affected.";
        public const string Busy = "Another load is under way. Try again in a moment.";
        public const string Gone = "This save is no longer on disk.";
        public const string OlderFormat = "This save was made by an older version of Spatium that this one cannot read.";
        public const string Migrated = "Save updated from an earlier version";

        /// <summary>The unknown-part line: <c>This save uses a part this version does not have ("antenna_hga_mk2"). It cannot be loaded.</c></summary>
        public static string MissingContent(string detail) => "This save uses a " + What(detail) + " this version does not have (\"" + Id(detail)
                                                               + "\"). It cannot be loaded.";

        /// <summary>The changed-content line: <c>3 parts changed since this save. It loads, but the flight may not continue as it would have.</c></summary>
        public static string ContentChanged(int count, string detail)
        {
            string what = What(detail);
            string noun = count == 1 ? what : what == "body" ? "bodies" : what + "s";
            return count.ToString(CultureInfo.InvariantCulture) + " " + noun + " changed since this save (\"" + Id(detail)
                   + "\"" + (count > 1 ? " and others" : string.Empty) + "). It loads, but the flight may not continue as it would have.";
        }

        /// <summary>The damaged file's details line: where the reading broke.</summary>
        public static string DamagedDetail(string field, int line, int position) =>
            field.Length == 0 && line <= 0 ? string.Empty
                : "Where it broke: " + (field.Length > 0 ? field : "the start") + (line > 0 ? ", line " + line.ToString(CultureInfo.InvariantCulture) + ", position "
                                                                                      + position.ToString(CultureInfo.InvariantCulture) : string.Empty);

        // ------------------------------------------------------------------ questions and refusals

        /// <summary>
        /// The exit question (UX §11.3): <c>Leave this flight? It is saved; CONTINUE resumes it.</c> when the leaving autosave can be written,
        /// else the reason it cannot (<c>Leave this flight? Nothing to save - the flight has ended.</c>).
        /// </summary>
        public static string LeavePrompt(SaveRefusal canSave) => canSave == SaveRefusal.None
            ? "Leave this flight? It is saved; CONTINUE resumes it."
            : "Leave this flight? " + Refusal(canSave) + ".";

        /// <summary>
        /// The leaving autosave failed (UX gate re-run, S6): its cause from the refusal table, then whether to leave all the same
        /// (<see cref="LeaveWithoutSavingButton"/> / <see cref="StayButton"/>), and the save there is to come back to —
        /// <c>Could not save - disk full. Nothing was overwritten. Leave without saving? The last save is quicksave, T+ 0d 00:12.</c>
        /// <paramref name="lastSave"/> and <paramref name="lastSaveMet"/> are the flight's newest save's name and MET; an empty name (no save of
        /// this flight) drops the last sentence.
        /// </summary>
        public static string LeaveUnsavedPrompt(SaveRefusal refusal, string lastSave, string lastSaveMet)
        {
            RefusalWords words = Words(refusal);
            return words.Cause + (words.NothingOverwritten ? ". Nothing was overwritten" : string.Empty) + ". Leave without saving?"
                   + (string.IsNullOrEmpty(lastSave) ? string.Empty : " The last save is " + lastSave + ", " + lastSaveMet + ".");
        }

        public static string OverwritePrompt(string name, string met) => "Overwrite \"" + name + "\" (" + met + ")?";

        public static string DeletePrompt(SaveEntry entry) => entry.Compatibility == SaveCompatibility.Damaged
            ? "Delete this damaged file? This cannot be undone."
            : "Delete \"" + entry.Name + "\"? This cannot be undone.";

        /// <summary>A save the player asked for, not written (UX §11.2): <c>Could not save - disk full; the flight continues, nothing was overwritten</c>.</summary>
        public static string Refusal(SaveRefusal refusal)
        {
            RefusalWords words = Words(refusal);
            return words.Cause + words.InFlight;
        }

        /// <summary>The refusal table (UX §11.2), the one home of each refusal's words: its cause, what the in-flight line adds, and whether a failed write left the old file as it was.</summary>
        static RefusalWords Words(SaveRefusal refusal)
        {
            switch (refusal)
            {
                case SaveRefusal.FlightEnded: return new RefusalWords("Nothing to save - the flight has ended", string.Empty, false);
                case SaveRefusal.NoFlight: return new RefusalWords("Nothing to save - no flight", string.Empty, false);
                case SaveRefusal.StorageFailed: return new RefusalWords("Could not save - disk full", "; the flight continues, nothing was overwritten", true);
                case SaveRefusal.InvalidName: return new RefusalWords(NameInvalid, string.Empty, false);
                case SaveRefusal.Unwritable: return new RefusalWords("Could not save - the flight could not be written", "; nothing was overwritten", true);
                default: return new RefusalWords(string.Empty, string.Empty, false);
            }
        }

        readonly struct RefusalWords
        {
            public RefusalWords(string cause, string inFlight, bool nothingOverwritten)
            {
                Cause = cause;
                InFlight = inFlight;
                NothingOverwritten = nothingOverwritten;
            }

            public string Cause { get; }
            public string InFlight { get; }
            public bool NothingOverwritten { get; }
        }

        /// <summary>The content record's kind in words: <c>part:capsule_2m5</c> → part, <c>body:Moon</c> → body, <c>settings:…</c> → setting.</summary>
        static string What(string detail)
        {
            int colon = detail?.IndexOf(':') ?? -1;
            string kind = colon > 0 ? detail.Substring(0, colon) : "part";
            return kind == "settings" ? "setting" : kind;
        }

        static string Id(string detail)
        {
            int colon = detail?.IndexOf(':') ?? -1;
            return colon >= 0 ? detail.Substring(colon + 1) : detail ?? string.Empty;
        }
    }
}
