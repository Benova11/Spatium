namespace Spatium.Meta.Saves
{
    /// <summary>
    /// The flight save file's constants (S6 T5). Version policy: <see cref="Version"/> is the envelope and encoding; it moves when the
    /// layout or an encoding rule changes, with one migration step per older version (<see cref="SaveMigrationTable"/>; version 1 is the
    /// first, so the table is empty). A file of a higher version is never loaded (<see cref="LoadFailure.NewerBuild"/>). The state's own
    /// shape (Core's types and fields) is fingerprinted separately in the header's <c>schema</c>: a save of another shape still loads
    /// (fields matched by name; a field the file lacks keeps its constructor default, one the build lacks is skipped) but is listed as
    /// <see cref="SaveCompatibility.OtherBuild"/> — not step-for-step identical.
    /// </summary>
    public static class SaveFormat
    {
        /// <summary>The format this build writes.</summary>
        public const int Version = 1;

        /// <summary>The value of the file's <c>format</c> property (what makes a JSON file a Spatium flight save).</summary>
        public const string Magic = "spatium-flight-save";

        /// <summary>A save file's extension.</summary>
        public const string Extension = ".save.json";
    }
}
