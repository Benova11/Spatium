using System;
using Spatium.Core.Bodies;
using Spatium.Core.Vehicles;

namespace Spatium.Meta.Saves
{
    /// <summary>The three kinds of save (living-vehicle UX §11.2). Stable values: the file records the name.</summary>
    public enum SaveSlotKind
    {
        /// <summary><c>F5</c>: the newest and the previous are kept per flight.</summary>
        Quick = 0,

        /// <summary>Made by the game at its moments (<see cref="AutosaveMoment"/>): a ring per flight, the launch one kept for the flight's life.</summary>
        Auto = 1,

        /// <summary>Named on the save screen: kept until deleted; saving under the same name replaces it.</summary>
        Named = 2,
    }

    /// <summary>
    /// When an autosave was made: a checkpoint moment (<c>CheckpointKind</c>, taken by Core's checkpoint phase; <see cref="AutosaveMoments"/>
    /// maps them) or the engine side's (UX §11.2: every 10 min of wall time in a coast, and leaving the flight). Stable values.
    /// </summary>
    public enum AutosaveMoment
    {
        /// <summary>Not an autosave.</summary>
        None = 0,

        /// <summary>On the pad as the ascent was engaged — what "Revert to launch" loads. Kept for the flight's life.</summary>
        Launch = 1,

        /// <summary>Ten minutes before a program-engaged burn's ignition ("TEI − 10 min").</summary>
        BeforeBurn = 2,

        /// <summary>Just down on an airless body.</summary>
        Touchdown = 3,

        /// <summary>In orbit after ASCENT from a surface.</summary>
        OrbitAfterAscent = 4,

        /// <summary>ENTRY's PREP engaged.</summary>
        EntryPrep = 5,

        /// <summary>The periodic autosave in a coast (its own ring of <see cref="SaveSlotPolicy.PeriodicKept"/>).</summary>
        Periodic = 6,

        /// <summary>Leaving the flight (the entry screen's CONTINUE resumes it).</summary>
        LeavingFlight = 7,

        /// <summary>The ascent's orbit reached (S6 T6b; "orbit reached (Earth)").</summary>
        OrbitReached = 8,

        /// <summary>A program-engaged burn's cut-off (S6 T6b; "TLI cut-off", "LOI done").</summary>
        BurnDone = 9,
    }

    /// <summary>Whether a listed save continues this build's flight step for step (UX §11.4).</summary>
    public enum SaveCompatibility
    {
        /// <summary>Same build, same platform, same state schema: continues bit-identically.</summary>
        Identical = 0,

        /// <summary>Another build or platform (or the state's shape changed): loads, but not step-for-step identically ("other build").</summary>
        OtherBuild = 1,

        /// <summary>A newer format than this build reads: listed, cannot be loaded.</summary>
        NewerBuild = 2,

        /// <summary>The file could not be read: listed as damaged so it can be deleted; other saves are unaffected.</summary>
        Damaged = 3,
    }

    /// <summary>
    /// One save as the save/load screens list it (UX §11.3, §15 <c>saves[]</c>): plain facts, SI; the UI words and formats them
    /// (situation text, MET, local time). Read from the file's header without loading the state.
    /// </summary>
    public sealed class SaveEntry
    {
        public SaveEntry(string slotId, SaveHeader header, SaveSummary summary, SaveCompatibility compatibility)
        {
            SlotId = slotId ?? throw new ArgumentNullException(nameof(slotId));
            Header = header ?? SaveHeader.Unknown;
            Summary = summary ?? SaveSummary.Empty;
            Compatibility = compatibility;
        }

        /// <summary>A damaged file: listed by id so it can be deleted.</summary>
        public static SaveEntry Damaged(string slotId) => new SaveEntry(slotId, SaveHeader.Unknown, SaveSummary.Empty, SaveCompatibility.Damaged);

        /// <summary>The storage id (what load and delete take).</summary>
        public string SlotId { get; }

        public SaveHeader Header { get; }

        public SaveSummary Summary { get; }

        public SaveCompatibility Compatibility { get; }

        public SaveSlotKind Kind => Header.Kind;

        /// <summary>The name shown: the player's for a named save, <c>quicksave</c>, or the autosave's moment (the UI words it).</summary>
        public string Name => Header.Name;

        public string FlightId => Header.FlightId;

        public AutosaveMoment Moment => Header.Moment;

        public DateTime SavedUtc => Header.SavedUtc;

        public double MissionElapsed => Summary.MissionElapsed;

        public Situation Situation => Summary.Situation;

        public BodyId Body => Summary.Body;

        public string VehicleName => Summary.VehicleName;

        public int Crew => Summary.Crew;

        /// <summary>True when the save can be offered for loading (not damaged, not newer).</summary>
        public bool Loadable => Compatibility == SaveCompatibility.Identical || Compatibility == SaveCompatibility.OtherBuild;
    }
}
