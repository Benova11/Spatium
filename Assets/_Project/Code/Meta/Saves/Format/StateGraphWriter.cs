using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using Newtonsoft.Json;
using Spatium.Core.Simulation;

namespace Spatium.Meta.Saves
{
    /// <summary>
    /// Writes object graphs of simulation state as JSON (S6 T5), one operation per instance: <see cref="Scan"/> every value first (it finds
    /// the objects reachable twice and every type written), then <see cref="Write"/> them. The walk is <see cref="IStateShape"/>'s — the
    /// copier's — so the save covers exactly what a checkpoint copies. Encoding:
    /// <list type="bullet">
    /// <item>A class: a JSON object of its fields by name (<see cref="StateFieldMap"/>), in field order.</item>
    /// <item>A struct: likewise, by value.</item>
    /// <item>A list or array: a JSON array; a dictionary: an array of <c>[key, value]</c> pairs in its enumeration order (so a loaded
    /// dictionary enumerates in the same order).</item>
    /// <item>A double: its 16 hex bit digits (<see cref="DoubleBits"/>); a float its 8; integers as JSON numbers (<c>ulong</c> as a
    /// decimal string); enums by name (<c>Enum.ToString</c>: a value with no name as its number); strings as strings.</item>
    /// <item>An object reachable more than once carries <c>"$id": n</c> where first written and is <c>{"$ref": n}</c> after, so it loads
    /// as one object (identity kept, as the copier's map keeps it). A value whose type is not the declared one carries <c>"$t"</c>
    /// (<see cref="StateTypeNames"/>); a list, array, dictionary or struct that needs <c>$id</c>/<c>$t</c> is wrapped as
    /// <c>{"$id", "$t", "$v": value}</c>; a dictionary with a non-default comparer carries <c>"$cmp"</c>.</item>
    /// </list>
    /// A type the walker does not accept throws <see cref="SaveFormatException"/> naming the field path.
    /// </summary>
    public sealed class StateGraphWriter
    {
        readonly IStateShape _shape;
        readonly StateTypeNames _names;
        readonly StateFieldMap _fields;
        readonly HashSet<object> _seen = new HashSet<object>(ReferenceIdentity.Instance);
        readonly HashSet<object> _shared = new HashSet<object>(ReferenceIdentity.Instance);
        readonly Dictionary<object, int> _ids = new Dictionary<object, int>(ReferenceIdentity.Instance);
        readonly HashSet<Type> _types = new HashSet<Type>();

        public StateGraphWriter(IStateShape shape, StateTypeNames names, StateFieldMap fields)
        {
            _shape = shape;
            _names = names;
            _fields = fields;
        }

        /// <summary>Every class and struct type scanned (the schema fingerprint's set).</summary>
        public IReadOnlyCollection<Type> Types => _types;

        /// <summary>Walks <paramref name="value"/> before writing: finds shared objects and the types written; throws on a type the save does not write.</summary>
        public void Scan(object value)
        {
            if (value == null)
            {
                return;
            }

            Type type = value.GetType();
            StateKind kind = _shape.KindOf(type);
            if (kind == StateKind.Unsupported || (type.IsArray && type.GetArrayRank() != 1))
            {
                throw new SaveFormatException($"the save does not write {type}");
            }

            if (IsCompound(type, kind))
            {
                _types.Add(type);
            }

            if (!type.IsValueType && type != typeof(string))
            {
                if (!_seen.Add(value))
                {
                    _shared.Add(value);
                    return;
                }
            }

            switch (kind)
            {
                case StateKind.Object:
                case StateKind.Struct:
                case StateKind.Shared when IsCompound(type, kind):
                    foreach (StateField field in _fields.FieldsOf(type))
                    {
                        try
                        {
                            Scan(field.Info.GetValue(value));
                        }
                        catch (SaveFormatException exception)
                        {
                            throw exception.Within(field.Name);
                        }
                    }

                    break;
                case StateKind.List:
                case StateKind.Array:
                    var list = (IList)value;
                    for (int i = 0; i < list.Count; i++)
                    {
                        try
                        {
                            Scan(list[i]);
                        }
                        catch (SaveFormatException exception)
                        {
                            throw exception.Within("[" + i.ToString(CultureInfo.InvariantCulture) + "]");
                        }
                    }

                    break;
                case StateKind.Dictionary:
                    IDictionaryEnumerator entry = ((IDictionary)value).GetEnumerator();
                    while (entry.MoveNext())
                    {
                        Scan(entry.Key);
                        Scan(entry.Value);
                    }

                    break;
            }
        }

        /// <summary>Writes <paramref name="value"/> as a field declared <paramref name="declared"/> (after every value was scanned).</summary>
        public void Write(JsonWriter writer, object value, Type declared)
        {
            if (value == null)
            {
                writer.WriteNull();
                return;
            }

            Type type = value.GetType();
            StateKind kind = _shape.KindOf(type);
            bool typed = type != declared;
            int id = -1;
            if (!type.IsValueType && type != typeof(string))
            {
                if (_ids.TryGetValue(value, out int known))
                {
                    writer.WriteStartObject();
                    writer.WritePropertyName("$ref");
                    writer.WriteValue(known);
                    writer.WriteEndObject();
                    return;
                }

                if (_shared.Contains(value))
                {
                    id = _ids.Count;
                    _ids[value] = id;
                }
            }

            string comparer = kind == StateKind.Dictionary ? ComparerName(value, type) : null;
            if (kind == StateKind.Object || (IsCompound(type, kind) && !typed))
            {
                writer.WriteStartObject();
                WriteMeta(writer, id, typed ? type : null, null);
                WriteFields(writer, value, type);
                writer.WriteEndObject();
                return;
            }

            if (id >= 0 || typed || comparer != null)
            {
                writer.WriteStartObject();
                WriteMeta(writer, id, typed ? type : null, comparer);
                writer.WritePropertyName("$v");
                WriteBare(writer, value, type, kind);
                writer.WriteEndObject();
                return;
            }

            WriteBare(writer, value, type, kind);
        }

        void WriteMeta(JsonWriter writer, int id, Type type, string comparer)
        {
            if (id >= 0)
            {
                writer.WritePropertyName("$id");
                writer.WriteValue(id);
            }

            if (type != null)
            {
                writer.WritePropertyName("$t");
                writer.WriteValue(_names.NameOf(type));
            }

            if (comparer != null)
            {
                writer.WritePropertyName("$cmp");
                writer.WriteValue(comparer);
            }
        }

        void WriteFields(JsonWriter writer, object value, Type type)
        {
            foreach (StateField field in _fields.FieldsOf(type))
            {
                writer.WritePropertyName(field.Name);
                Write(writer, field.Info.GetValue(value), field.Info.FieldType);
            }
        }

        void WriteBare(JsonWriter writer, object value, Type type, StateKind kind)
        {
            switch (kind)
            {
                case StateKind.List:
                case StateKind.Array:
                    Type element = type.IsArray ? type.GetElementType() : type.GetGenericArguments()[0];
                    var list = (IList)value;
                    writer.WriteStartArray();
                    for (int i = 0; i < list.Count; i++)
                    {
                        Write(writer, list[i], element);
                    }

                    writer.WriteEndArray();
                    return;
                case StateKind.Dictionary:
                    Type[] arguments = type.GetGenericArguments();
                    IDictionaryEnumerator entry = ((IDictionary)value).GetEnumerator();
                    writer.WriteStartArray();
                    while (entry.MoveNext())
                    {
                        writer.WriteStartArray();
                        Write(writer, entry.Key, arguments[0]);
                        Write(writer, entry.Value, arguments[1]);
                        writer.WriteEndArray();
                    }

                    writer.WriteEndArray();
                    return;
            }

            if (IsCompound(type, kind))
            {
                writer.WriteStartObject();
                WriteFields(writer, value, type);
                writer.WriteEndObject();
                return;
            }

            WriteScalar(writer, value, type);
        }

        static void WriteScalar(JsonWriter writer, object value, Type type)
        {
            if (type.IsEnum)
            {
                writer.WriteValue(value.ToString());
            }
            else if (type == typeof(double))
            {
                writer.WriteValue(DoubleBits.Format((double)value));
            }
            else if (type == typeof(float))
            {
                writer.WriteValue(DoubleBits.Format((float)value));
            }
            else if (type == typeof(string))
            {
                writer.WriteValue((string)value);
            }
            else if (type == typeof(bool))
            {
                writer.WriteValue((bool)value);
            }
            else if (type == typeof(ulong))
            {
                writer.WriteValue(((ulong)value).ToString(CultureInfo.InvariantCulture));
            }
            else if (type == typeof(decimal))
            {
                writer.WriteValue(((decimal)value).ToString(CultureInfo.InvariantCulture));
            }
            else if (type == typeof(char))
            {
                writer.WriteValue(((char)value).ToString());
            }
            else
            {
                // int, long, short, ushort, byte, sbyte, uint: exact as JSON integers.
                writer.WriteValue(Convert.ToInt64(value, CultureInfo.InvariantCulture));
            }
        }

        /// <summary>Null for the default comparer; a name for the string comparers the save knows; throws for any other.</summary>
        static string ComparerName(object dictionary, Type type)
        {
            object comparer = type.GetProperty("Comparer").GetValue(dictionary);
            Type key = type.GetGenericArguments()[0];
            object fallback = typeof(EqualityComparer<>).MakeGenericType(key).GetProperty("Default").GetValue(null);
            if (comparer == null || comparer.Equals(fallback))
            {
                return null;
            }

            if (ReferenceEquals(comparer, StringComparer.Ordinal))
            {
                return "ordinal";
            }

            if (ReferenceEquals(comparer, StringComparer.OrdinalIgnoreCase))
            {
                return "ordinal_ignore_case";
            }

            throw new SaveFormatException($"the save does not write a dictionary compared by {comparer.GetType()}");
        }

        /// <summary>A class or struct written field by field (not a primitive, enum, string or decimal).</summary>
        internal static bool IsCompound(Type type, StateKind kind) =>
            kind == StateKind.Object || kind == StateKind.Struct
            || (kind == StateKind.Shared && type.IsValueType && !type.IsPrimitive && !type.IsEnum && type != typeof(decimal));
    }
}
