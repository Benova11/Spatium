using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using Newtonsoft.Json;
using Spatium.Core.Simulation;

namespace Spatium.Meta.Saves
{
    /// <summary>
    /// Reads what <see cref="StateGraphWriter"/> wrote into fresh objects (S6 T5), one operation per instance over one JSON reader:
    /// <c>$id</c>/<c>$ref</c> rebuild shared objects as one; <c>$t</c> names the runtime type (resolved only among the types the roots
    /// and sections reach, and only if it fits the declared type); fields are matched by name — one this build lacks is skipped and counted, one the
    /// file lacks keeps the constructor's default. Anything malformed throws <see cref="SaveFormatException"/> with the field path; the
    /// codec turns it into <see cref="LoadFailure.Corrupt"/>.
    /// </summary>
    public sealed class StateGraphReader
    {
        readonly IStateShape _shape;
        readonly StateTypeNames _names;
        readonly StateFieldMap _fields;
        readonly JsonReader _reader;
        readonly Dictionary<int, object> _ids = new Dictionary<int, object>();
        readonly HashSet<Type> _types = new HashSet<Type>();
        readonly HashSet<Type> _allowed;

        /// <param name="allowed">The only Spatium types a <c>$t</c> may name (<see cref="StateTypeReach"/>): what the roots and sections reach.</param>
        public StateGraphReader(IStateShape shape, StateTypeNames names, StateFieldMap fields, JsonReader reader, HashSet<Type> allowed)
        {
            _shape = shape;
            _names = names;
            _fields = fields;
            _reader = reader;
            _allowed = allowed ?? throw new ArgumentNullException(nameof(allowed));
        }

        /// <summary>Every class and struct type read (the schema fingerprint's set).</summary>
        public IReadOnlyCollection<Type> Types => _types;

        /// <summary>Fields in the file this build does not have (skipped).</summary>
        public int SkippedFields { get; private set; }

        /// <summary>Reads the value at the reader's current token as a field declared <paramref name="declared"/>; leaves the reader on its last token.</summary>
        public object Read(Type declared)
        {
            switch (_reader.TokenType)
            {
                case JsonToken.Null:
                    if (declared.IsValueType)
                    {
                        throw new SaveFormatException($"null for a {declared.Name}");
                    }

                    return null;
                case JsonToken.StartObject:
                    return ReadObject(declared);
                case JsonToken.StartArray:
                    return ReadBare(Kind(declared, declared), declared, -1, null);
                default:
                    return ReadScalar(declared);
            }
        }

        object ReadObject(Type declared)
        {
            Next();
            int id = -1;
            Type type = declared;
            string comparer = null;
            while (_reader.TokenType == JsonToken.PropertyName && ((string)_reader.Value).StartsWith("$", StringComparison.Ordinal))
            {
                string meta = (string)_reader.Value;
                Next();
                switch (meta)
                {
                    case "$ref":
                        object target = Reference(ReadInt());
                        Next();
                        Expect(JsonToken.EndObject);
                        if (!declared.IsInstanceOfType(target))
                        {
                            throw new SaveFormatException($"a reference to a {target.GetType().Name} where a {declared.Name} belongs");
                        }

                        return target;
                    case "$id":
                        id = ReadInt();
                        break;
                    case "$t":
                        type = Resolve(declared);
                        break;
                    case "$cmp":
                        comparer = _reader.Value as string;
                        break;
                    case "$v":
                        object value = ReadBare(Kind(type, declared), type, id, comparer);
                        Next();
                        Expect(JsonToken.EndObject);
                        return value;
                    default:
                        throw new SaveFormatException($"unknown property {meta}");
                }

                Next();
            }

            StateKind kind = Kind(type, declared);
            if (!StateGraphWriter.IsCompound(type, kind) || type.IsInterface || type.IsAbstract)
            {
                throw new SaveFormatException($"an object where a {type.Name} belongs");
            }

            return ReadFields(type, id);
        }

        /// <summary>Reads the fields of a class or struct; the reader is on its first property (or the end).</summary>
        object ReadFields(Type type, int id)
        {
            object target = _fields.NewInstance(type);
            _types.Add(type);
            if (id >= 0)
            {
                Register(id, target);
            }

            while (_reader.TokenType == JsonToken.PropertyName)
            {
                string name = (string)_reader.Value;
                Next();
                if (_fields.TryGetField(type, name, out FieldInfo field))
                {
                    try
                    {
                        field.SetValue(target, Read(field.FieldType));
                    }
                    catch (SaveFormatException exception)
                    {
                        throw exception.Within(name);
                    }
                }
                else
                {
                    _reader.Skip();
                    SkippedFields++;
                }

                Next();
            }

            Expect(JsonToken.EndObject);
            return target;
        }

        object ReadBare(StateKind kind, Type type, int id, string comparer)
        {
            switch (kind)
            {
                case StateKind.List:
                {
                    Expect(JsonToken.StartArray);
                    var list = (IList)Activator.CreateInstance(type);
                    Register(id, list);
                    Type element = type.GetGenericArguments()[0];
                    ReadElements(element, list);
                    return list;
                }
                case StateKind.Array:
                {
                    Expect(JsonToken.StartArray);
                    Type element = type.GetElementType();
                    var items = new List<object>();
                    ReadElements(element, items);
                    Array array = Array.CreateInstance(element, items.Count);
                    for (int i = 0; i < items.Count; i++)
                    {
                        array.SetValue(items[i], i);
                    }

                    Register(id, array);
                    return array;
                }
                case StateKind.Dictionary:
                    return ReadDictionary(type, id, comparer);
            }

            if (_reader.TokenType == JsonToken.StartObject && StateGraphWriter.IsCompound(type, kind))
            {
                Next();
                return ReadFields(type, id);
            }

            return ReadScalar(type);
        }

        void ReadElements(Type element, IList into)
        {
            Next();
            while (_reader.TokenType != JsonToken.EndArray)
            {
                try
                {
                    into.Add(Read(element));
                }
                catch (SaveFormatException exception)
                {
                    throw exception.Within("[" + into.Count.ToString(CultureInfo.InvariantCulture) + "]");
                }

                Next();
            }
        }

        object ReadDictionary(Type type, int id, string comparer)
        {
            Expect(JsonToken.StartArray);
            Type[] arguments = type.GetGenericArguments();
            object equality = comparer == null ? null
                : comparer == "ordinal" ? StringComparer.Ordinal
                : comparer == "ordinal_ignore_case" ? (object)StringComparer.OrdinalIgnoreCase
                : throw new SaveFormatException($"unknown comparer {comparer}");
            var dictionary = (IDictionary)(equality == null ? Activator.CreateInstance(type) : Activator.CreateInstance(type, equality));
            Register(id, dictionary);
            Next();
            while (_reader.TokenType != JsonToken.EndArray)
            {
                Expect(JsonToken.StartArray);
                Next();
                object key = Read(arguments[0]);
                Next();
                object value = Read(arguments[1]);
                Next();
                Expect(JsonToken.EndArray);
                if (key == null || dictionary.Contains(key))
                {
                    throw new SaveFormatException("a dictionary key missing or repeated");
                }

                dictionary.Add(key, value);
                Next();
            }

            return dictionary;
        }

        object ReadScalar(Type type)
        {
            object raw = _reader.Value;
            JsonToken token = _reader.TokenType;
            try
            {
                if (type.IsEnum)
                {
                    if (token == JsonToken.String)
                    {
                        // A name this build lacks (a member removed or renamed) is refused, never guessed: a migration renames it.
                        return Enum.Parse(type, (string)raw, false);
                    }

                    if (token == JsonToken.Integer)
                    {
                        return Enum.ToObject(type, (long)raw);
                    }
                }
                else if (type == typeof(double) && token == JsonToken.String && DoubleBits.TryParse((string)raw, out double d))
                {
                    return d;
                }
                else if (type == typeof(float) && token == JsonToken.String && DoubleBits.TryParse((string)raw, out float f))
                {
                    return f;
                }
                else if (type == typeof(string) && token == JsonToken.String)
                {
                    return raw;
                }
                else if (type == typeof(bool) && token == JsonToken.Boolean)
                {
                    return raw;
                }
                else if (type == typeof(ulong) && token == JsonToken.String)
                {
                    return ulong.Parse((string)raw, NumberStyles.None, CultureInfo.InvariantCulture);
                }
                else if (type == typeof(decimal) && token == JsonToken.String)
                {
                    return decimal.Parse((string)raw, NumberStyles.Number, CultureInfo.InvariantCulture);
                }
                else if (type == typeof(char) && token == JsonToken.String && ((string)raw).Length == 1)
                {
                    return ((string)raw)[0];
                }
                else if (type.IsPrimitive && token == JsonToken.Integer && raw is long integer)
                {
                    return Convert.ChangeType(integer, type, CultureInfo.InvariantCulture);
                }
            }
            catch (Exception exception) when (exception is ArgumentException || exception is FormatException || exception is OverflowException
                                              || exception is InvalidCastException)
            {
                throw new SaveFormatException($"'{raw}' is not a {type.Name}");
            }

            throw new SaveFormatException($"{token} '{raw}' where a {type.Name} belongs");
        }

        Type Resolve(Type declared)
        {
            string name = _reader.Value as string;
            if (!_names.TryResolve(name, out Type type))
            {
                throw new SaveFormatException($"unknown type {name}");
            }

            if (!Allowed(type))
            {
                throw new SaveFormatException($"type {name} is not one the state holds");
            }

            if (!declared.IsAssignableFrom(type))
            {
                throw new SaveFormatException($"a {type.Name} where a {declared.Name} belongs");
            }

            return type;
        }

        /// <summary>True when every Spatium type in <paramref name="type"/> (itself, its elements, its type arguments) is one the state reaches.</summary>
        bool Allowed(Type type)
        {
            if (type.IsArray)
            {
                return Allowed(type.GetElementType());
            }

            if (type.IsGenericType)
            {
                foreach (Type argument in type.GetGenericArguments())
                {
                    if (!Allowed(argument)) return false;
                }

                return true;
            }

            return type.IsPrimitive || type == typeof(string) || type == typeof(decimal) || _allowed.Contains(type);
        }

        StateKind Kind(Type type, Type declared)
        {
            StateKind kind = _shape.KindOf(type);
            if (kind == StateKind.Unsupported || type.IsInterface || (type.IsAbstract && kind != StateKind.Object))
            {
                throw new SaveFormatException($"no type given for a {declared.Name}");
            }

            return kind;
        }

        object Reference(int id)
        {
            if (!_ids.TryGetValue(id, out object target))
            {
                throw new SaveFormatException($"a reference to object {id} before it was written");
            }

            return target;
        }

        void Register(int id, object value)
        {
            if (id < 0)
            {
                return;
            }

            if (_ids.ContainsKey(id))
            {
                throw new SaveFormatException($"object {id} written twice");
            }

            _ids[id] = value;
        }

        int ReadInt()
        {
            if (_reader.TokenType != JsonToken.Integer || !(_reader.Value is long value) || value < 0 || value > int.MaxValue)
            {
                throw new SaveFormatException("an object id that is not a whole number");
            }

            return (int)value;
        }

        void Next()
        {
            if (!_reader.Read())
            {
                throw new SaveFormatException("the file ends early");
            }
        }

        void Expect(JsonToken token)
        {
            if (_reader.TokenType != token)
            {
                throw new SaveFormatException($"{_reader.TokenType} where {token} belongs");
            }
        }
    }
}
