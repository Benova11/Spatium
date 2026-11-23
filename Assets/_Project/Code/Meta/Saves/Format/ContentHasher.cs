using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using Spatium.Core.Simulation;

namespace Spatium.Meta.Saves
{
    /// <summary>
    /// A data hash of a definition record (part, body, settings; S6 T5): FNV-1a 64 over every field reachable from it, walked as the state
    /// is (<see cref="IStateShape"/>) — doubles by their bits, strings by their characters, enums by value, lists, arrays and dictionaries
    /// in order, the runtime type's name where it differs from the declared one, an object reached again by its first index (cycles and
    /// sharing). Deterministic for one build's data; any change of a number, a name or a shape changes it. Thread-safe on distinct calls.
    /// </summary>
    public sealed class ContentHasher
    {
        const ulong Offset = 14695981039346656037UL, Prime = 1099511628211UL;

        readonly IStateShape _shape;

        public ContentHasher(IStateShape shape)
        {
            _shape = shape;
        }

        /// <summary>16 hex digits of <paramref name="record"/>'s hash.</summary>
        public string Hash(object record)
        {
            var walk = new Walk(_shape);
            walk.Value(record, typeof(object));
            return walk.Hash.ToString("x16", CultureInfo.InvariantCulture);
        }

        sealed class Walk
        {
            readonly IStateShape _shape;
            readonly Dictionary<object, int> _seen = new Dictionary<object, int>(ReferenceIdentity.Instance);

            public Walk(IStateShape shape)
            {
                _shape = shape;
            }

            public ulong Hash { get; private set; } = Offset;

            public void Value(object value, Type declared)
            {
                if (value == null)
                {
                    Byte(0);
                    return;
                }

                Type type = value.GetType();
                if (type != declared)
                {
                    Text(type.FullName ?? type.Name);
                }

                if (!type.IsValueType && !(value is string))
                {
                    if (_seen.TryGetValue(value, out int index))
                    {
                        Byte(1);
                        Long(index);
                        return;
                    }

                    _seen[value] = _seen.Count;
                }

                if (Scalar(value, type))
                {
                    return;
                }

                StateKind kind = _shape.KindOf(type);
                if (kind == StateKind.Object || kind == StateKind.Struct || (kind == StateKind.Shared && type.IsValueType))
                {
                    foreach (System.Reflection.FieldInfo field in _shape.FieldsOf(type))
                    {
                        Value(field.GetValue(value), field.FieldType);
                    }

                    return;
                }

                if (value is IDictionary dictionary)
                {
                    IDictionaryEnumerator entry = dictionary.GetEnumerator();
                    while (entry.MoveNext())
                    {
                        Value(entry.Key, typeof(object));
                        Value(entry.Value, typeof(object));
                    }

                    return;
                }

                if (value is IEnumerable sequence)
                {
                    long count = 0;
                    foreach (object item in sequence)
                    {
                        Value(item, typeof(object));
                        count++;
                    }

                    Long(count);
                    return;
                }

                // Anything else (a delegate, a reflection object): its type's name only.
                Text(type.FullName ?? type.Name);
            }

            bool Scalar(object value, Type type)
            {
                switch (value)
                {
                    case double d:
                        Long(BitConverter.DoubleToInt64Bits(d));
                        return true;
                    case float f:
                        Long(BitConverter.ToInt32(BitConverter.GetBytes(f), 0));
                        return true;
                    case string s:
                        Text(s);
                        return true;
                    case bool b:
                        Byte(b ? (byte)1 : (byte)0);
                        return true;
                    case ulong u:
                        Long(unchecked((long)u));
                        return true;
                    case decimal m:
                        Text(m.ToString(CultureInfo.InvariantCulture));
                        return true;
                    case char c:
                        Long(c);
                        return true;
                }

                if (type.IsEnum || type.IsPrimitive)
                {
                    Long(Convert.ToInt64(value, CultureInfo.InvariantCulture));
                    return true;
                }

                return false;
            }

            void Text(string text)
            {
                Long(text.Length);
                foreach (char c in text)
                {
                    Byte((byte)c);
                    Byte((byte)(c >> 8));
                }
            }

            void Long(long value)
            {
                for (int i = 0; i < 8; i++)
                {
                    Byte((byte)(value >> (8 * i)));
                }
            }

            void Byte(byte value)
            {
                unchecked
                {
                    Hash = (Hash ^ value) * Prime;
                }
            }
        }
    }
}
