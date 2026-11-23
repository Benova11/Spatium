using System;
using System.Collections.Generic;
using Spatium.Core.Bodies;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Meta.Saves
{
    /// <summary>The session's definitions a save is checked against: the part catalogue, the bodies, and the simulation's settings records by name.</summary>
    public sealed class SaveContentSources
    {
        public SaveContentSources(IPartCatalog parts, IBodyCatalog bodies, IReadOnlyList<KeyValuePair<string, object>> settings)
        {
            Parts = parts ?? throw new ArgumentNullException(nameof(parts));
            Bodies = bodies ?? throw new ArgumentNullException(nameof(bodies));
            Settings = settings ?? Array.Empty<KeyValuePair<string, object>>();
        }

        public IPartCatalog Parts { get; }
        public IBodyCatalog Bodies { get; }

        /// <summary>Settings records (SimulationSettings, …) by a stable name.</summary>
        public IReadOnlyList<KeyValuePair<string, object>> Settings { get; }
    }

    /// <summary>The outcome of checking a save's content manifest against this build's.</summary>
    public readonly struct ContentCheck
    {
        public ContentCheck(LoadFailure failure, string first, int count)
        {
            Failure = failure;
            First = first ?? string.Empty;
            Count = count;
        }

        /// <summary><see cref="LoadFailure.None"/>, <see cref="LoadFailure.ContentChanged"/> or <see cref="LoadFailure.MissingContent"/> (missing wins).</summary>
        public LoadFailure Failure { get; }

        /// <summary>The first missing record when one is missing, else the first changed one (<c>part:capsule_2m5</c>).</summary>
        public string First { get; }

        /// <summary>Records missing or changed.</summary>
        public int Count { get; }
    }

    /// <summary>
    /// Builds a save's <see cref="ContentManifest"/> and checks a loaded one (S6 T5): the parts the saved vehicles are made of (by
    /// definition id, from every vehicle's parts), every body, every settings record — each hashed (<see cref="ContentHasher"/>, memoised
    /// per id: definitions are immutable for a session). Thread-safe.
    /// </summary>
    public sealed class SaveContent
    {
        readonly SaveContentSources _sources;
        readonly ContentHasher _hasher;
        readonly object _gate = new object();
        readonly Dictionary<string, string> _hashes = new Dictionary<string, string>(StringComparer.Ordinal);

        public SaveContent(SaveContentSources sources, ContentHasher hasher)
        {
            _sources = sources;
            _hasher = hasher;
        }

        /// <summary>The manifest for a save of <paramref name="universe"/>.</summary>
        public ContentManifest Build(UniverseState universe)
        {
            var records = new List<ContentRecord>();
            var parts = new SortedSet<string>(StringComparer.Ordinal);
            foreach (VehicleState vehicle in universe.Vehicles)
            {
                foreach (PartState part in vehicle.Parts)
                {
                    if (part.DefinitionId != null)
                    {
                        parts.Add(part.DefinitionId);
                    }
                }
            }

            foreach (string id in parts)
            {
                records.Add(new ContentRecord(ContentManifest.Part, id, _sources.Parts.TryGet(id, out PartDefinition definition) ? Hash(ContentManifest.Part, id, definition) : string.Empty));
            }

            foreach (CelestialBodyDefinition body in _sources.Bodies.Bodies)
            {
                records.Add(new ContentRecord(ContentManifest.Body, body.Id.Value, Hash(ContentManifest.Body, body.Id.Value, body)));
            }

            foreach (KeyValuePair<string, object> settings in _sources.Settings)
            {
                records.Add(new ContentRecord(ContentManifest.Settings, settings.Key, Hash(ContentManifest.Settings, settings.Key, settings.Value)));
            }

            return new ContentManifest(records);
        }

        /// <summary>Compares a save's manifest with this build's definitions (in the manifest's order: parts, bodies, settings).</summary>
        public ContentCheck Check(ContentManifest saved)
        {
            string firstMissing = null, firstChanged = null;
            int count = 0;
            foreach (ContentRecord record in saved.Records)
            {
                if (!TryCurrent(record, out string hash))
                {
                    firstMissing = firstMissing ?? record.ToString();
                    count++;
                }
                else if (hash != record.Hash)
                {
                    firstChanged = firstChanged ?? record.ToString();
                    count++;
                }
            }

            return firstMissing != null ? new ContentCheck(LoadFailure.MissingContent, firstMissing, count)
                : firstChanged != null ? new ContentCheck(LoadFailure.ContentChanged, firstChanged, count)
                : new ContentCheck(LoadFailure.None, null, 0);
        }

        bool TryCurrent(ContentRecord record, out string hash)
        {
            hash = null;
            switch (record.Kind)
            {
                case ContentManifest.Part:
                    if (_sources.Parts.TryGet(record.Id, out PartDefinition part))
                    {
                        hash = Hash(record.Kind, record.Id, part);
                    }

                    break;
                case ContentManifest.Body:
                    var body = new BodyId(record.Id);
                    if (_sources.Bodies.Contains(body))
                    {
                        hash = Hash(record.Kind, record.Id, _sources.Bodies.Get(body));
                    }

                    break;
                case ContentManifest.Settings:
                    foreach (KeyValuePair<string, object> settings in _sources.Settings)
                    {
                        if (settings.Key == record.Id)
                        {
                            hash = Hash(record.Kind, record.Id, settings.Value);
                        }
                    }

                    // A settings record this build no longer has changes the flight, but nothing is missing to build it: changed.
                    hash = hash ?? string.Empty;
                    break;
            }

            return hash != null;
        }

        string Hash(string kind, string id, object definition)
        {
            string key = kind + ":" + id;
            lock (_gate)
            {
                if (_hashes.TryGetValue(key, out string known))
                {
                    return known;
                }
            }

            string hash = _hasher.Hash(definition);
            lock (_gate)
            {
                _hashes[key] = hash;
            }

            return hash;
        }
    }
}
