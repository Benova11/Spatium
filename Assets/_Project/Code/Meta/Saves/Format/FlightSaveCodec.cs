using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Spatium.Core.Simulation;

namespace Spatium.Meta.Saves
{
    /// <summary>The flight save file format (pure: document ↔ text). Thread-safe: saves are encoded and decoded off the main thread.</summary>
    public interface IFlightSaveCodec
    {
        /// <summary>The document as save text (its header's schema filled in); throws <see cref="SaveFormatException"/> for state it cannot write.</summary>
        EncodedSave Encode(FlightSaveDocument document);

        /// <summary>Reads a whole save into fresh objects, the roots as <paramref name="rootTypes"/>; never throws.</summary>
        SaveDecodeResult Decode(string text, IReadOnlyList<Type> rootTypes);

        /// <summary>Reads only the header, summary and content (the save list); stops before the state. Never throws.</summary>
        SaveDecodeResult ReadHeader(string text);
    }

    /// <summary>
    /// The reference <see cref="IFlightSaveCodec"/> (S6 T5): one JSON object, compact, written in this order so a list reads the head and
    /// stops — <c>format</c> (<see cref="SaveFormat.Magic"/>), <c>format_version</c>, <c>header</c>, <c>summary</c>, <c>content</c>,
    /// <c>carry</c>, <c>sections</c> (engine-side, by key, ordinal order), <c>state</c> (an array: one graph per root, one identity map over
    /// all roots and sections; <see cref="StateGraphWriter"/>). Reading: a newer <c>format_version</c> is refused before anything else; an
    /// older one is parsed to a tree, migrated (<see cref="SaveMigrationTable"/>) and read from the tree; the current one streams. JSON
    /// damage or a broken graph is <see cref="LoadFailure.Corrupt"/> with the field path and line/position once the head was valid,
    /// <see cref="LoadFailure.Unreadable"/> before; so is a file naming a type outside what the roots and the registered sections reach
    /// (<see cref="StateTypeReach"/>). No culture is involved anywhere (invariant formatting, doubles as bits).
    /// </summary>
    public sealed class FlightSaveCodec : IFlightSaveCodec
    {
        readonly IStateShape _shape;
        readonly StateTypeNames _names;
        readonly StateFieldMap _fields;
        readonly SaveMigrationTable _migrations;
        readonly SaveSectionTypes _sections;
        readonly StateTypeReach _reach;

        /// <param name="sections">The engine-side sections' value types: with the roots, the only Spatium types a file may name (S6 gate-4 N3).</param>
        public FlightSaveCodec(IStateShape shape, SaveMigrationTable migrations, SaveSectionTypes sections)
        {
            _shape = shape;
            _names = new StateTypeNames(shape);
            _fields = new StateFieldMap(shape, _names);
            _migrations = migrations;
            _sections = sections ?? throw new ArgumentNullException(nameof(sections));
            _reach = new StateTypeReach(shape);
        }

        public EncodedSave Encode(FlightSaveDocument document)
        {
            var graph = new StateGraphWriter(_shape, _names, _fields);
            var sections = new List<KeyValuePair<string, object>>(document.Sections);
            sections.Sort((a, b) => string.CompareOrdinal(a.Key, b.Key));
            Scan(graph, "state", document.Roots);
            foreach (KeyValuePair<string, object> section in sections)
            {
                Scan(graph, "sections." + section.Key, new[] { section.Value });
            }

            SaveHeader h = document.Header;
            var header = new SaveHeader(SaveFormat.Version, h.Build, h.Platform, Schema(graph.Types), h.Kind, h.Name, h.FlightId, h.Moment, h.SavedUtc);
            var text = new StringBuilder(1 << 20);
            using (var writer = new JsonTextWriter(new StringWriter(text, CultureInfo.InvariantCulture)) { Formatting = Formatting.None })
            {
                writer.WriteStartObject();
                writer.WritePropertyName("format");
                writer.WriteValue(SaveFormat.Magic);
                writer.WritePropertyName("format_version");
                writer.WriteValue(SaveFormat.Version);
                writer.WritePropertyName("header");
                SaveEnvelope.WriteHeader(writer, header);
                writer.WritePropertyName("summary");
                SaveEnvelope.WriteSummary(writer, document.Summary);
                writer.WritePropertyName("content");
                SaveEnvelope.WriteContent(writer, document.Content);
                writer.WritePropertyName("carry");
                SaveEnvelope.WriteCarry(writer, document.Carry);
                writer.WritePropertyName("sections");
                writer.WriteStartObject();
                foreach (KeyValuePair<string, object> section in sections)
                {
                    writer.WritePropertyName(section.Key);
                    graph.Write(writer, section.Value, typeof(object));
                }

                writer.WriteEndObject();
                writer.WritePropertyName("state");
                writer.WriteStartArray();
                foreach (object root in document.Roots)
                {
                    graph.Write(writer, root, root.GetType());
                }

                writer.WriteEndArray();
                writer.WriteEndObject();
            }

            return new EncodedSave(text.ToString(), header);
        }

        public SaveDecodeResult Decode(string text, IReadOnlyList<Type> rootTypes) => Read(text, rootTypes);

        public SaveDecodeResult ReadHeader(string text) => Read(text, null);

        /// <summary>A full read with <paramref name="rootTypes"/>, a head-only read with null.</summary>
        SaveDecodeResult Read(string text, IReadOnlyList<Type> rootTypes)
        {
            if (string.IsNullOrEmpty(text))
            {
                return SaveDecodeResult.Failed(LoadFailure.Unreadable, -1);
            }

            var head = new Head();
            JsonReader reader = Reader(text);
            try
            {
                return ReadFile(reader, head, rootTypes, false);
            }
            catch (MigrationNeeded)
            {
                return Migrate(text, head, rootTypes);
            }
            catch (Exception exception) when (exception is SaveFormatException || exception is JsonException || exception is FormatException
                                              || exception is ArgumentException || exception is InvalidCastException || exception is OverflowException)
            {
                return Damage(reader, head, exception);
            }
        }

        SaveDecodeResult Migrate(string text, Head head, IReadOnlyList<Type> rootTypes)
        {
            JsonReader reader = null;
            try
            {
                JObject tree = JObject.Parse(text);
                for (int version = head.Version; version < SaveFormat.Version; version++)
                {
                    if (!_migrations.TryGet(version, out ISaveMigration step))
                    {
                        return SaveDecodeResult.Failed(LoadFailure.OlderFormat, head.Version);
                    }

                    step.Migrate(tree);
                }

                int from = head.Version;
                head = new Head();
                reader = new JTokenReader(tree);
                SaveDecodeResult result = ReadFile(reader, head, rootTypes, true);
                return result.Succeeded ? SaveDecodeResult.Read(result.Document, from, true, result.SchemaMatches) : result;
            }
            catch (Exception exception) when (exception is SaveFormatException || exception is JsonException || exception is FormatException
                                              || exception is ArgumentException || exception is InvalidCastException || exception is OverflowException)
            {
                return Damage(reader, head, exception);
            }
        }

        SaveDecodeResult ReadFile(JsonReader reader, Head head, IReadOnlyList<Type> rootTypes, bool migrated)
        {
            SaveEnvelope.Next(reader);
            SaveEnvelope.Expect(reader, JsonToken.StartObject);
            SaveHeader header = null;
            SaveSummary summary = SaveSummary.Empty;
            ContentManifest content = ContentManifest.Empty;
            CoordinatorCarry carry = CoordinatorCarry.None;
            var sections = new List<KeyValuePair<string, object>>();
            object[] roots = null;
            StateGraphReader graph = rootTypes == null ? null : new StateGraphReader(_shape, _names, _fields, reader, Allowed(rootTypes));
            while (SaveEnvelope.Next(reader) == JsonToken.PropertyName)
            {
                string name = (string)reader.Value;
                SaveEnvelope.Next(reader);
                if (!head.Valid && name != "format" && name != "format_version")
                {
                    // The head (format, version) comes first: anything else first is not a Spatium save.
                    return SaveDecodeResult.Failed(LoadFailure.Unreadable, -1);
                }

                switch (name)
                {
                    case "format":
                        head.Magic = reader.Value as string == SaveFormat.Magic;
                        if (!head.Magic) return SaveDecodeResult.Failed(LoadFailure.Unreadable, -1);
                        break;
                    case "format_version":
                        if (!head.Magic || reader.TokenType != JsonToken.Integer) return SaveDecodeResult.Failed(LoadFailure.Unreadable, -1);
                        head.Version = (int)Math.Min(int.MaxValue, Math.Max(-1, (long)reader.Value));
                        if (head.Version > SaveFormat.Version) return NewerOrHeader(reader, head, rootTypes);
                        if (head.Version < SaveFormat.Version && !migrated) throw new MigrationNeeded();
                        break;
                    case "header":
                        header = SaveEnvelope.ReadHeader(reader, head.Version);
                        break;
                    case "summary":
                        summary = SaveEnvelope.ReadSummary(reader);
                        break;
                    case "content":
                        content = SaveEnvelope.ReadContent(reader);
                        break;
                    case "carry" when rootTypes == null:
                    case "sections" when rootTypes == null:
                    case "state" when rootTypes == null:
                        return HeadOnly(header, summary, content, head.Version, migrated);
                    case "carry":
                        carry = SaveEnvelope.ReadCarry(reader);
                        break;
                    case "sections":
                        ReadSections(reader, graph, sections);
                        break;
                    case "state":
                        roots = ReadRoots(reader, graph, rootTypes);
                        break;
                    default:
                        reader.Skip();
                        break;
                }
            }

            if (rootTypes == null)
            {
                return HeadOnly(header, summary, content, head.Version, migrated);
            }

            if (header == null || roots == null)
            {
                throw new SaveFormatException(header == null ? "no header" : "no state");
            }

            var document = new FlightSaveDocument(header, summary, content, carry, roots, sections);
            return SaveDecodeResult.Read(document, head.Version, migrated, Schema(graph.Types) == header.Schema);
        }

        SaveDecodeResult NewerOrHeader(JsonReader reader, Head head, IReadOnlyList<Type> rootTypes)
        {
            if (rootTypes != null)
            {
                return SaveDecodeResult.Failed(LoadFailure.NewerBuild, head.Version);
            }

            // The list shows a newer save with what its head says, when that much can be read.
            try
            {
                SaveEnvelope.Next(reader);
                if (reader.TokenType == JsonToken.PropertyName && (string)reader.Value == "header")
                {
                    SaveEnvelope.Next(reader);
                    SaveHeader header = SaveEnvelope.ReadHeader(reader, head.Version);
                    return SaveDecodeResult.Read(new FlightSaveDocument(header, null, null, CoordinatorCarry.None, null, null), head.Version, false, false);
                }
            }
            catch (Exception exception) when (exception is SaveFormatException || exception is JsonException || exception is FormatException)
            {
                // Unknown layout: listed without its head.
            }

            return SaveDecodeResult.Failed(LoadFailure.NewerBuild, head.Version);
        }

        static SaveDecodeResult HeadOnly(SaveHeader header, SaveSummary summary, ContentManifest content, int version, bool migrated)
        {
            if (header == null)
            {
                throw new SaveFormatException("no header");
            }

            return SaveDecodeResult.Read(new FlightSaveDocument(header, summary, content, CoordinatorCarry.None, null, null), version, migrated, false);
        }

        static void ReadSections(JsonReader reader, StateGraphReader graph, List<KeyValuePair<string, object>> sections)
        {
            SaveEnvelope.Expect(reader, JsonToken.StartObject);
            while (SaveEnvelope.Next(reader) == JsonToken.PropertyName)
            {
                string key = (string)reader.Value;
                SaveEnvelope.Next(reader);
                try
                {
                    sections.Add(new KeyValuePair<string, object>(key, graph.Read(typeof(object))));
                }
                catch (SaveFormatException exception)
                {
                    throw exception.Within("sections." + key);
                }
            }
        }

        static object[] ReadRoots(JsonReader reader, StateGraphReader graph, IReadOnlyList<Type> rootTypes)
        {
            SaveEnvelope.Expect(reader, JsonToken.StartArray);
            var roots = new object[rootTypes.Count];
            for (int i = 0; i < roots.Length; i++)
            {
                SaveEnvelope.Next(reader);
                try
                {
                    roots[i] = graph.Read(rootTypes[i]);
                }
                catch (SaveFormatException exception)
                {
                    throw exception.Within("state[" + i.ToString(CultureInfo.InvariantCulture) + "]");
                }

                if (roots[i] == null)
                {
                    throw new SaveFormatException($"state[{i}] is missing");
                }
            }

            SaveEnvelope.Next(reader);
            SaveEnvelope.Expect(reader, JsonToken.EndArray);
            return roots;
        }

        static SaveDecodeResult Damage(JsonReader reader, Head head, Exception exception)
        {
            if (!head.Valid)
            {
                return SaveDecodeResult.Failed(LoadFailure.Unreadable, head.Version);
            }

            var info = reader as IJsonLineInfo;
            int line = info != null && info.HasLineInfo() ? info.LineNumber : 0;
            int position = info != null && info.HasLineInfo() ? info.LinePosition : 0;
            string field = exception is SaveFormatException format ? format.Path + ": " + exception.GetBaseException().Message : exception.Message;
            return SaveDecodeResult.Damaged(head.Version, field, line, position);
        }

        /// <summary>The fingerprint of the state's shape: every class and struct written, by name, with its fields — FNV-1a 64 over the sorted lines.</summary>
        string Schema(IReadOnlyCollection<Type> types)
        {
            var lines = new List<string>(types.Count);
            foreach (Type type in types)
            {
                lines.Add(_fields.Fingerprint(type));
            }

            lines.Sort(string.CompareOrdinal);
            ulong hash = 14695981039346656037UL;
            foreach (string line in lines)
            {
                foreach (char c in line)
                {
                    unchecked
                    {
                        hash = (hash ^ c) * 1099511628211UL;
                    }
                }

                hash = unchecked((hash ^ '\n') * 1099511628211UL);
            }

            return hash.ToString("x16", CultureInfo.InvariantCulture);
        }

        /// <summary>The types a file read into <paramref name="rootTypes"/> may name: those the roots and the sections' types reach.</summary>
        HashSet<Type> Allowed(IReadOnlyList<Type> rootTypes)
        {
            var roots = new List<Type>(rootTypes);
            roots.AddRange(_sections.Types);
            return _reach.From(roots);
        }

        static void Scan(StateGraphWriter graph, string where, IReadOnlyList<object> values)
        {
            for (int i = 0; i < values.Count; i++)
            {
                try
                {
                    graph.Scan(values[i]);
                }
                catch (SaveFormatException exception)
                {
                    throw exception.Within(where + (values.Count > 1 ? "[" + i.ToString(CultureInfo.InvariantCulture) + "]" : string.Empty));
                }
            }
        }

        static JsonReader Reader(string text) => new JsonTextReader(new StringReader(text))
        {
            DateParseHandling = DateParseHandling.None,
            FloatParseHandling = FloatParseHandling.Double,
            Culture = CultureInfo.InvariantCulture,
            MaxDepth = 256,
        };

        /// <summary>What the file's first two properties said.</summary>
        sealed class Head
        {
            public bool Magic;
            public int Version = -1;
            public bool Valid => Magic && Version >= 0;
        }

        /// <summary>An older version found while streaming: re-read through the migration table.</summary>
        sealed class MigrationNeeded : Exception
        {
        }
    }
}
