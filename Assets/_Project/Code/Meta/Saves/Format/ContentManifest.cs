using System;
using System.Collections.Generic;

namespace Spatium.Meta.Saves
{
    /// <summary>One content record a save was made against: its kind (<c>part</c>, <c>body</c>, <c>settings</c>), id and data hash.</summary>
    public readonly struct ContentRecord
    {
        public ContentRecord(string kind, string id, string hash)
        {
            Kind = kind;
            Id = id;
            Hash = hash;
        }

        public string Kind { get; }
        public string Id { get; }

        /// <summary>16 hex digits of the record's data hash (<see cref="ContentHasher"/>).</summary>
        public string Hash { get; }

        /// <summary><c>kind:id</c>, as a load result names it.</summary>
        public override string ToString() => Kind + ":" + Id;
    }

    /// <summary>
    /// The content a save was made against (S6 T5): every part definition the saved vehicles use, every body, every simulation settings
    /// record — by id and data hash, sorted by kind then id (ordinal). On load the same records of this build are hashed and compared
    /// before any state is replaced: an id this build lacks is <see cref="LoadFailure.MissingContent"/>, a changed hash
    /// <see cref="LoadFailure.ContentChanged"/>.
    /// </summary>
    public sealed class ContentManifest
    {
        public const string Part = "part", Body = "body", Settings = "settings";

        readonly List<ContentRecord> _records;

        public ContentManifest(IEnumerable<ContentRecord> records)
        {
            _records = new List<ContentRecord>(records ?? Array.Empty<ContentRecord>());
            _records.Sort((a, b) =>
            {
                int kind = string.CompareOrdinal(a.Kind, b.Kind);
                return kind != 0 ? kind : string.CompareOrdinal(a.Id, b.Id);
            });
        }

        public static ContentManifest Empty { get; } = new ContentManifest(null);

        public IReadOnlyList<ContentRecord> Records => _records;
    }
}
