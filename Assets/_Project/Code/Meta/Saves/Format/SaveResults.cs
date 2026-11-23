namespace Spatium.Meta.Saves
{
    /// <summary>
    /// Why a save could not be loaded (S6 T5; UX §11.4 words each). Every kind is found before any live state is replaced: a failed load
    /// leaves the flight exactly as it was. Stable values.
    /// </summary>
    public enum LoadFailure
    {
        None = 0,

        /// <summary>No save with that id (deleted meanwhile).</summary>
        NotFound = 1,

        /// <summary>Written by a newer format than this build reads ("made by a newer version of Spatium").</summary>
        NewerBuild = 2,

        /// <summary>An older format with no migration to this one (older formats with one migrate silently and load).</summary>
        OlderFormat = 3,

        /// <summary>
        /// A part, body or settings record the save was made against differs in this build (<see cref="FlightLoadResult.ContentDetail"/>
        /// names the first; <see cref="FlightLoadResult.ChangedContent"/> counts them). Refused unless loaded with
        /// <see cref="ContentPolicy.AcceptChanged"/> ("It loads, but the flight may not continue as it would have").
        /// </summary>
        ContentChanged = 4,

        /// <summary>The save uses a part or body this build does not have (<see cref="FlightLoadResult.ContentDetail"/> names it). Never loads.</summary>
        MissingContent = 5,

        /// <summary>The file is damaged: valid in part, then broken (<see cref="FlightLoadResult.ErrorField"/> and the position say where).</summary>
        Corrupt = 6,

        /// <summary>Not a Spatium save at all, or unreadable from the start (no header).</summary>
        Unreadable = 7,

        /// <summary>Refused now: a scene change or another load is under way. Nothing was done; ask again.</summary>
        Busy = 8,
    }

    /// <summary>What a load does with a save whose content (part, body, settings data) changed since it was made (no bool flags, rules).</summary>
    public enum ContentPolicy
    {
        /// <summary>Refuse it as <see cref="LoadFailure.ContentChanged"/> (the first ask; the UI then offers "Load anyway").</summary>
        RefuseChanged = 0,

        /// <summary>Load it anyway (the player's "Load anyway").</summary>
        AcceptChanged = 1,
    }

    /// <summary>The outcome of a load (never an exception).</summary>
    public sealed class FlightLoadResult
    {
        FlightLoadResult(LoadFailure failure, SaveEntry entry, string contentDetail, int changedContent, string errorField, int line, int position,
            bool migrated, int fileFormatVersion)
        {
            Failure = failure;
            Entry = entry;
            ContentDetail = contentDetail ?? string.Empty;
            ChangedContent = changedContent;
            ErrorField = errorField ?? string.Empty;
            Line = line;
            Position = position;
            Migrated = migrated;
            FileFormatVersion = fileFormatVersion;
        }

        public static FlightLoadResult Loaded(SaveEntry entry, bool migrated, int changedContent, string contentDetail) =>
            new FlightLoadResult(LoadFailure.None, entry, contentDetail, changedContent, null, 0, 0, migrated, entry?.Header.FormatVersion ?? -1);

        public static FlightLoadResult Failed(LoadFailure failure, int fileFormatVersion = -1) =>
            new FlightLoadResult(failure, null, null, 0, null, 0, 0, false, fileFormatVersion);

        public static FlightLoadResult Content(LoadFailure failure, SaveEntry entry, string first, int count) =>
            new FlightLoadResult(failure, entry, first, count, null, 0, 0, false, entry?.Header.FormatVersion ?? -1);

        public static FlightLoadResult Damaged(string field, int line, int position, int fileFormatVersion) =>
            new FlightLoadResult(LoadFailure.Corrupt, null, null, 0, field, line, position, false, fileFormatVersion);

        public LoadFailure Failure { get; }

        public bool Succeeded => Failure == LoadFailure.None;

        /// <summary>The save loaded (or refused for its content), as listed; null when the file could not be read.</summary>
        public SaveEntry Entry { get; }

        /// <summary>The first differing or missing content: <c>part:capsule_2m5</c>, <c>body:Moon</c>, <c>settings:SimulationSettings</c>.</summary>
        public string ContentDetail { get; }

        /// <summary>How many content records differ (UX: "3 parts changed since this save").</summary>
        public int ChangedContent { get; }

        /// <summary>For <see cref="LoadFailure.Corrupt"/>: the field path being read when the file broke (e.g. <c>state.objects[3].Parts[12]</c>).</summary>
        public string ErrorField { get; }

        /// <summary>For <see cref="LoadFailure.Corrupt"/>: the line and character position in the file (1-based; 0 when unknown).</summary>
        public int Line { get; }

        public int Position { get; }

        /// <summary>The save was in an older format and was migrated ("Save updated from an earlier version").</summary>
        public bool Migrated { get; }

        public int FileFormatVersion { get; }
    }

    /// <summary>Why a save was not written (stable values; the UI words them).</summary>
    public enum SaveRefusal
    {
        None = 0,

        /// <summary>"Nothing to save - the flight has ended" (the active vehicle is lost, or the mission record has ended).</summary>
        FlightEnded = 1,

        /// <summary>No flight to save (no active vehicle, or not in a flight scene).</summary>
        NoFlight = 2,

        /// <summary>The disk refused the write (full, permissions): the flight continues, nothing was overwritten.</summary>
        StorageFailed = 3,

        /// <summary>A named save's name is empty or longer than <see cref="SaveSlotPolicy.MaxNameLength"/>.</summary>
        InvalidName = 4,

        /// <summary>The state could not be written (a state type the save does not know: a bug, caught by the state-graph guard test).</summary>
        Unwritable = 5,
    }

    /// <summary>The outcome of a save.</summary>
    public sealed class FlightSaveResult
    {
        FlightSaveResult(SaveRefusal refusal, SaveEntry entry)
        {
            Refusal = refusal;
            Entry = entry;
        }

        public static FlightSaveResult Saved(SaveEntry entry) => new FlightSaveResult(SaveRefusal.None, entry);

        public static FlightSaveResult Refused(SaveRefusal refusal) => new FlightSaveResult(refusal, null);

        public SaveRefusal Refusal { get; }

        public bool Succeeded => Refusal == SaveRefusal.None;

        /// <summary>The save as listed (the indicator's <c>SAVED  quicksave</c>); null when refused.</summary>
        public SaveEntry Entry { get; }
    }
}
