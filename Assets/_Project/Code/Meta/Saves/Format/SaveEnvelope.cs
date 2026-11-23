using System;
using System.Collections.Generic;
using System.Globalization;
using Newtonsoft.Json;
using Spatium.Core.Bodies;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Meta.Saves
{
    /// <summary>
    /// The save file's readable parts (S6 T5): <c>header</c>, <c>summary</c>, <c>content</c> and <c>carry</c> as JSON objects with
    /// snake_case names. Summary numbers are plain decimals for people (null for NaN); the carry, which a resume depends on, is in hex bits.
    /// Unknown properties are skipped (a newer minor addition), missing ones take their defaults.
    /// </summary>
    static class SaveEnvelope
    {
        public static void WriteHeader(JsonWriter w, SaveHeader header)
        {
            w.WriteStartObject();
            Property(w, "build", header.Build);
            Property(w, "platform", header.Platform);
            Property(w, "schema", header.Schema);
            Property(w, "kind", header.Kind.ToString());
            Property(w, "name", header.Name);
            Property(w, "flight", header.FlightId);
            Property(w, "moment", header.Moment.ToString());
            Property(w, "saved_utc", header.SavedUtc.ToString("o", CultureInfo.InvariantCulture));
            w.WriteEndObject();
        }

        public static SaveHeader ReadHeader(JsonReader r, int version)
        {
            Dictionary<string, object> values = ReadFlat(r);
            return new SaveHeader(version, Text(values, "build"), Text(values, "platform"), Text(values, "schema"),
                Enum<SaveSlotKind>(values, "kind"), Text(values, "name"), Text(values, "flight"), Enum<AutosaveMoment>(values, "moment"),
                DateTime.ParseExact(Text(values, "saved_utc"), "o", CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind));
        }

        public static void WriteSummary(JsonWriter w, SaveSummary s)
        {
            w.WriteStartObject();
            Property(w, "vehicle", s.VehicleName);
            Property(w, "body", s.Body.IsNone ? string.Empty : s.Body.Value);
            Property(w, "situation", s.Situation.ToString());
            Number(w, "periapsis_m", s.PeriapsisAltitude);
            Number(w, "apoapsis_m", s.ApoapsisAltitude);
            w.WritePropertyName("crew");
            w.WriteValue(s.Crew);
            Number(w, "met_s", s.MissionElapsed);
            Number(w, "time_s", s.SimulationTime);
            w.WriteEndObject();
        }

        public static SaveSummary ReadSummary(JsonReader r)
        {
            Dictionary<string, object> v = ReadFlat(r);
            string body = Text(v, "body");
            return new SaveSummary(Text(v, "vehicle"), string.IsNullOrEmpty(body) ? BodyId.None : new BodyId(body), Enum<Situation>(v, "situation"),
                Real(v, "periapsis_m"), Real(v, "apoapsis_m"), (int)Integer(v, "crew"), Real(v, "met_s"), Real(v, "time_s"));
        }

        public static void WriteContent(JsonWriter w, ContentManifest content)
        {
            w.WriteStartArray();
            foreach (ContentRecord record in content.Records)
            {
                w.WriteStartArray();
                w.WriteValue(record.Kind);
                w.WriteValue(record.Id);
                w.WriteValue(record.Hash);
                w.WriteEndArray();
            }

            w.WriteEndArray();
        }

        public static ContentManifest ReadContent(JsonReader r)
        {
            Expect(r, JsonToken.StartArray);
            var records = new List<ContentRecord>();
            while (Next(r) != JsonToken.EndArray)
            {
                Expect(r, JsonToken.StartArray);
                string kind = NextString(r), id = NextString(r), hash = NextString(r);
                Next(r);
                Expect(r, JsonToken.EndArray);
                records.Add(new ContentRecord(kind, id, hash));
            }

            return new ContentManifest(records);
        }

        public static void WriteCarry(JsonWriter w, CoordinatorCarry carry)
        {
            w.WriteStartObject();
            Property(w, "accumulator", DoubleBits.Format(carry.Accumulator));
            Property(w, "step_length", DoubleBits.Format(carry.StepLength));
            Property(w, "alpha", DoubleBits.Format(carry.InterpolationAlpha));
            w.WritePropertyName("step_before_rails");
            w.WriteValue(carry.StepBeforeRails);
            w.WriteEndObject();
        }

        public static CoordinatorCarry ReadCarry(JsonReader r)
        {
            Dictionary<string, object> v = ReadFlat(r);
            return new CoordinatorCarry(Bits(v, "accumulator"), Bits(v, "step_length"), Bits(v, "alpha"), v.TryGetValue("step_before_rails", out object b) && b is bool flag && flag);
        }

        /// <summary>A flat JSON object (scalars only) as name → value; the reader ends on its EndObject.</summary>
        static Dictionary<string, object> ReadFlat(JsonReader r)
        {
            Expect(r, JsonToken.StartObject);
            var values = new Dictionary<string, object>(StringComparer.Ordinal);
            while (Next(r) == JsonToken.PropertyName)
            {
                string name = (string)r.Value;
                Next(r);
                if (r.TokenType == JsonToken.StartObject || r.TokenType == JsonToken.StartArray)
                {
                    r.Skip();
                    continue;
                }

                values[name] = r.Value;
            }

            Expect(r, JsonToken.EndObject);
            return values;
        }

        static void Property(JsonWriter w, string name, string value)
        {
            w.WritePropertyName(name);
            w.WriteValue(value);
        }

        static void Number(JsonWriter w, string name, double value)
        {
            w.WritePropertyName(name);
            if (double.IsNaN(value) || double.IsInfinity(value))
            {
                w.WriteNull();
            }
            else
            {
                w.WriteValue(value);
            }
        }

        static string Text(Dictionary<string, object> v, string name) => v.TryGetValue(name, out object o) && o is string s ? s : string.Empty;

        static double Real(Dictionary<string, object> v, string name) =>
            v.TryGetValue(name, out object o) && o != null ? Convert.ToDouble(o, CultureInfo.InvariantCulture) : double.NaN;

        static long Integer(Dictionary<string, object> v, string name) => v.TryGetValue(name, out object o) && o is long l ? l : 0;

        static double Bits(Dictionary<string, object> v, string name)
        {
            if (!v.TryGetValue(name, out object o) || !(o is string s) || !DoubleBits.TryParse(s, out double d))
            {
                throw new SaveFormatException($"carry.{name} is not a double's bits");
            }

            return d;
        }

        static T Enum<T>(Dictionary<string, object> v, string name) where T : struct =>
            System.Enum.TryParse(Text(v, name), false, out T value) ? value : default;

        static string NextString(JsonReader r)
        {
            Next(r);
            if (r.TokenType != JsonToken.String)
            {
                throw new SaveFormatException("a content record is not three strings");
            }

            return (string)r.Value;
        }

        public static JsonToken Next(JsonReader r)
        {
            if (!r.Read())
            {
                throw new SaveFormatException("the file ends early");
            }

            return r.TokenType;
        }

        public static void Expect(JsonReader r, JsonToken token)
        {
            if (r.TokenType != token)
            {
                throw new SaveFormatException($"{r.TokenType} where {token} belongs");
            }
        }
    }
}
