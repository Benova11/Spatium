using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace Spatium.Core.Simulation
{
    /// <summary>Deep copies of the simulation's state objects (the in-memory checkpoints, UX §12.1).</summary>
    public interface IStateCopier
    {
        /// <summary>A deep copy of <paramref name="source"/>: every object reachable from it copied once (shared references stay shared).</summary>
        T Copy<T>(T source) where T : class;

        /// <summary>Overwrites every field of <paramref name="target"/> with a deep copy of <paramref name="source"/>'s (the live object keeps its identity).</summary>
        void CopyInto<T>(T target, T source) where T : class;
    }

    /// <summary>
    /// The reference <see cref="IStateCopier"/>: a reflection walk over every instance field (public and private, through the base types),
    /// so any state added later is copied without a mapper to keep in step (the reason it is reflective: the save mapper is not built yet,
    /// rules §9). Strings, primitives and enums are shared (immutable); structs are copied by value with their reference fields deep-copied;
    /// arrays element by element; objects through an identity map (a graph's sharing and cycles kept). Delegates, reflection objects and
    /// <see cref="Type"/>s are shared, never copied. Not for per-frame use: it allocates.
    /// </summary>
    public sealed class StateCopier : IStateCopier
    {
        const BindingFlags Fields = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

        readonly Dictionary<Type, FieldInfo[]> _fields = new Dictionary<Type, FieldInfo[]>();
        readonly Dictionary<Type, bool> _plain = new Dictionary<Type, bool>();

        public T Copy<T>(T source) where T : class => (T)Copy(source, new Dictionary<object, object>(IdentityComparer.Instance));

        public void CopyInto<T>(T target, T source) where T : class
        {
            if (target == null) throw new ArgumentNullException(nameof(target));
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (target.GetType() != source.GetType()) throw new ArgumentException("target and source differ in type", nameof(source));
            var map = new Dictionary<object, object>(IdentityComparer.Instance) { [source] = target };
            foreach (FieldInfo field in FieldsOf(source.GetType()))
            {
                field.SetValue(target, Copy(field.GetValue(source), map));
            }
        }

        object Copy(object source, Dictionary<object, object> map)
        {
            if (source == null)
            {
                return null;
            }

            Type type = source.GetType();
            if (IsPlain(type) || source is Delegate || source is MemberInfo)
            {
                return source;
            }

            if (type.IsValueType)
            {
                object boxed = source;
                foreach (FieldInfo field in FieldsOf(type))
                {
                    if (!IsPlain(field.FieldType))
                    {
                        field.SetValue(boxed, Copy(field.GetValue(boxed), map));
                    }
                }

                return boxed;
            }

            if (map.TryGetValue(source, out object done))
            {
                return done;
            }

            if (source is Array array)
            {
                var lengths = new int[array.Rank];
                for (int d = 0; d < lengths.Length; d++)
                {
                    lengths[d] = array.GetLength(d);
                }

                Array copy = Array.CreateInstance(type.GetElementType(), lengths);
                map[source] = copy;
                if (IsPlain(type.GetElementType()))
                {
                    Array.Copy(array, copy, array.Length);
                    return copy;
                }

                var index = new int[array.Rank];
                for (int i = 0; i < array.Length; i++)
                {
                    int rest = i;
                    for (int d = array.Rank - 1; d >= 0; d--)
                    {
                        index[d] = rest % lengths[d];
                        rest /= lengths[d];
                    }

                    copy.SetValue(Copy(array.GetValue(index), map), index);
                }

                return copy;
            }

            object instance = RuntimeHelpers.GetUninitializedObject(type);
            map[source] = instance;
            foreach (FieldInfo field in FieldsOf(type))
            {
                field.SetValue(instance, Copy(field.GetValue(source), map));
            }

            return instance;
        }

        /// <summary>A type copied by sharing: primitives, enums, strings, decimals, and structs with no reference fields at any depth.</summary>
        bool IsPlain(Type type)
        {
            if (type.IsPrimitive || type.IsEnum || type == typeof(string) || type == typeof(decimal))
            {
                return true;
            }

            if (!type.IsValueType)
            {
                return false;
            }

            if (_plain.TryGetValue(type, out bool plain))
            {
                return plain;
            }

            _plain[type] = true;
            plain = true;
            foreach (FieldInfo field in FieldsOf(type))
            {
                plain &= IsPlain(field.FieldType);
            }

            _plain[type] = plain;
            return plain;
        }

        FieldInfo[] FieldsOf(Type type)
        {
            if (_fields.TryGetValue(type, out FieldInfo[] fields))
            {
                return fields;
            }

            var all = new List<FieldInfo>();
            for (Type t = type; t != null && t != typeof(object) && t != typeof(ValueType); t = t.BaseType)
            {
                all.AddRange(t.GetFields(Fields));
            }

            fields = all.ToArray();
            _fields[type] = fields;
            return fields;
        }

        sealed class IdentityComparer : IEqualityComparer<object>
        {
            public static readonly IdentityComparer Instance = new IdentityComparer();

            public new bool Equals(object x, object y) => ReferenceEquals(x, y);

            public int GetHashCode(object obj) => RuntimeHelpers.GetHashCode(obj);
        }
    }
}
