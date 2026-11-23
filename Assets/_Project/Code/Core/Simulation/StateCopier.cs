using System;
using System.Collections;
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

        /// <summary>A deep copy of each of <paramref name="roots"/>, through one identity map (an object reachable from two roots is copied once).</summary>
        object[] CopyAll(IReadOnlyList<object> roots);

        /// <summary>
        /// Overwrites each of <paramref name="targets"/> with a deep copy of the matching <paramref name="sources"/> entry, through one identity
        /// map (each source root maps to its live target, so a reference from one root to another lands on the live object).
        /// </summary>
        void CopyAllInto(IReadOnlyList<object> targets, IReadOnlyList<object> sources);
    }

    /// <summary>
    /// The reference <see cref="IStateCopier"/>: a reflection walk over every instance field (public and private, through the base types),
    /// so any state added later is copied without a mapper to keep in step (the reason it is reflective: the save mapper is not built yet,
    /// rules §9). What it copies, and how (<see cref="KindOf"/>; S5 T9, review C10):
    /// <list type="bullet">
    /// <item><b>Shared</b> (immutable): primitives, enums, strings, decimals, and structs with no reference fields at any depth.</item>
    /// <item><b>Structs</b> by value, their reference fields deep-copied.</item>
    /// <item><b>Arrays</b> element by element.</item>
    /// <item><b><c>List&lt;T&gt;</c></b> and <b><c>Dictionary&lt;K,V&gt;</c></b> through their public API — never their private fields, which
    /// differ between runtimes and may be stripped under IL2CPP.</item>
    /// <item><b>Spatium's own classes</b> field by field through an identity map (sharing and cycles kept). Their fields survive IL2CPP
    /// stripping by <c>Assets/_Project/Code/Core/link.xml</c>.</item>
    /// </list>
    /// Anything else in the state — a delegate, a reflection object, another library's class — is not supported: it throws rather than
    /// alias (and the state-graph test fails first). Not for per-frame use: it allocates.
    /// </summary>
    public sealed class StateCopier : IStateCopier
    {
        /// <summary>How the copier treats a field's type.</summary>
        public enum CopyKind
        {
            /// <summary>Not copyable: a state field of this type is a bug.</summary>
            Unsupported = 0,

            /// <summary>Immutable: shared.</summary>
            Shared = 1,

            /// <summary>A struct with reference fields: copied by value, its fields walked.</summary>
            Struct = 2,

            /// <summary>An array: copied element by element.</summary>
            Array = 3,

            /// <summary>A <c>List&lt;T&gt;</c>: copied through its public API.</summary>
            List = 4,

            /// <summary>A <c>Dictionary&lt;K,V&gt;</c>: copied through its public API.</summary>
            Dictionary = 5,

            /// <summary>One of Spatium's classes (or an abstract base / interface whose instances are): copied field by field.</summary>
            Object = 6,
        }

        const BindingFlags Fields = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
        static readonly string Namespace = typeof(StateCopier).Namespace.Substring(0, typeof(StateCopier).Namespace.IndexOf('.'));

        readonly Dictionary<Type, FieldInfo[]> _fields = new Dictionary<Type, FieldInfo[]>();
        readonly Dictionary<Type, bool> _plain = new Dictionary<Type, bool>();

        public T Copy<T>(T source) where T : class => (T)Copy(source, NewMap());

        public void CopyInto<T>(T target, T source) where T : class => CopyAllInto(new object[] { target }, new object[] { source });

        public object[] CopyAll(IReadOnlyList<object> roots)
        {
            var map = NewMap();
            var copies = new object[roots.Count];
            for (int i = 0; i < copies.Length; i++)
            {
                copies[i] = Copy(roots[i], map);
            }

            return copies;
        }

        public void CopyAllInto(IReadOnlyList<object> targets, IReadOnlyList<object> sources)
        {
            if (targets == null) throw new ArgumentNullException(nameof(targets));
            if (sources == null || sources.Count != targets.Count) throw new ArgumentException("one source per target", nameof(sources));
            var map = NewMap();
            for (int i = 0; i < targets.Count; i++)
            {
                if (targets[i] == null || sources[i] == null) throw new ArgumentNullException(nameof(targets));
                if (targets[i].GetType() != sources[i].GetType()) throw new ArgumentException("target and source differ in type", nameof(sources));
                if (KindOf(sources[i].GetType()) != CopyKind.Object) throw new NotSupportedException($"a root must be one of Spatium's classes: {sources[i].GetType()}");
                map[sources[i]] = targets[i];
            }

            for (int i = 0; i < targets.Count; i++)
            {
                foreach (FieldInfo field in FieldsOf(sources[i].GetType()))
                {
                    field.SetValue(targets[i], Copy(field.GetValue(sources[i]), map));
                }
            }
        }

        /// <summary>
        /// How a field declared as <paramref name="type"/> is copied (the state-graph test walks every field reachable from the universe
        /// state through this, so an unsupported type fails a test before it can alias a checkpoint).
        /// </summary>
        public CopyKind KindOf(Type type)
        {
            if (IsPlain(type))
            {
                return CopyKind.Shared;
            }

            if (type.IsArray)
            {
                return CopyKind.Array;
            }

            if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(List<>))
            {
                return CopyKind.List;
            }

            if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(Dictionary<,>))
            {
                return CopyKind.Dictionary;
            }

            if (type.Namespace == null || !(type.Namespace == Namespace || type.Namespace.StartsWith(Namespace + ".", StringComparison.Ordinal)))
            {
                return CopyKind.Unsupported;
            }

            return type.IsValueType ? CopyKind.Struct : CopyKind.Object;
        }

        /// <summary>The instance fields of <paramref name="type"/> the copier walks (its own and its base types').</summary>
        public IReadOnlyList<FieldInfo> FieldsOf(Type type)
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

        object Copy(object source, Dictionary<object, object> map)
        {
            if (source == null)
            {
                return null;
            }

            Type type = source.GetType();
            switch (KindOf(type))
            {
                case CopyKind.Shared:
                    return source;
                case CopyKind.Struct:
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

            switch (KindOf(type))
            {
                case CopyKind.Array:
                    return CopyArray((Array)source, map);
                case CopyKind.List:
                    return CopyList((IList)source, type, map);
                case CopyKind.Dictionary:
                    return CopyDictionary((IDictionary)source, type, map);
                case CopyKind.Object:
                    object instance = RuntimeHelpers.GetUninitializedObject(type);
                    map[source] = instance;
                    foreach (FieldInfo field in FieldsOf(type))
                    {
                        field.SetValue(instance, Copy(field.GetValue(source), map));
                    }

                    return instance;
                default:
                    throw new NotSupportedException($"the state copier does not copy {type} (S5 T9: no aliasing in a checkpoint)");
            }
        }

        object CopyArray(Array array, Dictionary<object, object> map)
        {
            var lengths = new int[array.Rank];
            for (int d = 0; d < lengths.Length; d++)
            {
                lengths[d] = array.GetLength(d);
            }

            Type element = array.GetType().GetElementType();
            Array copy = Array.CreateInstance(element, lengths);
            map[array] = copy;
            if (IsPlain(element))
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

        object CopyList(IList list, Type type, Dictionary<object, object> map)
        {
            var copy = (IList)Activator.CreateInstance(type, list.Count);
            map[list] = copy;
            for (int i = 0; i < list.Count; i++)
            {
                copy.Add(Copy(list[i], map));
            }

            return copy;
        }

        object CopyDictionary(IDictionary dictionary, Type type, Dictionary<object, object> map)
        {
            // The comparer is kept (a reference: comparers are stateless); entries are added in the source's enumeration order.
            object comparer = type.GetProperty(nameof(Dictionary<int, int>.Comparer)).GetValue(dictionary);
            var copy = (IDictionary)Activator.CreateInstance(type, dictionary.Count, comparer);
            map[dictionary] = copy;
            IDictionaryEnumerator entry = dictionary.GetEnumerator();
            while (entry.MoveNext())
            {
                copy.Add(Copy(entry.Key, map), Copy(entry.Value, map));
            }

            return copy;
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

        static Dictionary<object, object> NewMap() => new Dictionary<object, object>(IdentityComparer.Instance);

        sealed class IdentityComparer : IEqualityComparer<object>
        {
            public static readonly IdentityComparer Instance = new IdentityComparer();

            public new bool Equals(object x, object y) => ReferenceEquals(x, y);

            public int GetHashCode(object obj) => RuntimeHelpers.GetHashCode(obj);
        }
    }
}
