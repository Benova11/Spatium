using System;
using System.Collections.Generic;
using Spatium.Core.Simulation;

namespace Spatium.Meta.Saves
{
    /// <summary>
    /// A flight save in memory (S6 T5): the header and list summary, the content it was made against, the coordinator's carry, the
    /// simulation's state roots (private copies: the universe state and the control inputs, in <c>ISimulationRestore.RootTypes</c>' order)
    /// and the engine-side sections by key. What the codec writes and reads.
    /// </summary>
    public sealed class FlightSaveDocument
    {
        public FlightSaveDocument(SaveHeader header, SaveSummary summary, ContentManifest content, CoordinatorCarry carry, IReadOnlyList<object> roots,
            IReadOnlyList<KeyValuePair<string, object>> sections)
        {
            Header = header ?? throw new ArgumentNullException(nameof(header));
            Summary = summary ?? SaveSummary.Empty;
            Content = content ?? ContentManifest.Empty;
            Carry = carry;
            Roots = roots ?? Array.Empty<object>();
            Sections = sections ?? Array.Empty<KeyValuePair<string, object>>();
        }

        public SaveHeader Header { get; }
        public SaveSummary Summary { get; }
        public ContentManifest Content { get; }
        public CoordinatorCarry Carry { get; }
        public IReadOnlyList<object> Roots { get; }
        public IReadOnlyList<KeyValuePair<string, object>> Sections { get; }
    }

    /// <summary>A save as text, with the header actually written (its schema fingerprint filled in).</summary>
    public sealed class EncodedSave
    {
        public EncodedSave(string text, SaveHeader header)
        {
            Text = text;
            Header = header;
        }

        public string Text { get; }
        public SaveHeader Header { get; }
    }

    /// <summary>The outcome of reading a save's text (never an exception).</summary>
    public sealed class SaveDecodeResult
    {
        SaveDecodeResult(LoadFailure failure, FlightSaveDocument document, int fileVersion, bool migrated, bool schemaMatches, string errorField, int line,
            int position)
        {
            Failure = failure;
            Document = document;
            FileVersion = fileVersion;
            Migrated = migrated;
            SchemaMatches = schemaMatches;
            ErrorField = errorField ?? string.Empty;
            Line = line;
            Position = position;
        }

        public static SaveDecodeResult Read(FlightSaveDocument document, int fileVersion, bool migrated, bool schemaMatches) =>
            new SaveDecodeResult(LoadFailure.None, document, fileVersion, migrated, schemaMatches, null, 0, 0);

        public static SaveDecodeResult Failed(LoadFailure failure, int fileVersion) => new SaveDecodeResult(failure, null, fileVersion, false, false, null, 0, 0);

        public static SaveDecodeResult Damaged(int fileVersion, string field, int line, int position) =>
            new SaveDecodeResult(LoadFailure.Corrupt, null, fileVersion, false, false, field, line, position);

        public LoadFailure Failure { get; }
        public bool Succeeded => Failure == LoadFailure.None;

        /// <summary>The save (for a header-only read: header, summary and content, no roots).</summary>
        public FlightSaveDocument Document { get; }

        /// <summary>The file's <c>format_version</c> (−1 when unreadable).</summary>
        public int FileVersion { get; }

        public bool Migrated { get; }

        /// <summary>True when the state's shape in the file is this build's (a full read only).</summary>
        public bool SchemaMatches { get; }

        public string ErrorField { get; }
        public int Line { get; }
        public int Position { get; }
    }
}
