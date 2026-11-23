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
    /// so any state added later is copied without a mapper to keep in step. What it walks is <see cref="IStateShape"/>'s, shared with the
    /// save codec (S6 T5). What it copies, and how (S5 T9, review C10):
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
        readonly IStateShape _shape;

        public StateCopier(IStateShape shape)
        {
            _shape = shape ?? throw new ArgumentNullException(nameof(shape));
        }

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
                if (_shape.KindOf(sources[i].GetType()) != StateKind.Object) throw new NotSupportedException($"a root must be one of Spatium's classes: {sources[i].GetType()}");
                map[sources[i]] = targets[i];
            }

            for (int i = 0; i < targets.Count; i++)
            {
                foreach (FieldInfo field in _shape.FieldsOf(sources[i].GetType()))
                {
                    field.SetValue(targets[i], Copy(field.GetValue(sources[i]), map));
                }
            }
        }

        object Copy(object source, Dictionary<object, object> map)
        {
            if (source == null)
            {
                return null;
            }

            Type type = source.GetType();
            StateKind kind = _shape.KindOf(type);
            switch (kind)
            {
                case StateKind.Shared:
                    return source;
                case StateKind.Struct:
                    object boxed = source;
                    foreach (FieldInfo field in _shape.FieldsOf(type))
                    {
                        if (!_shape.IsPlain(field.FieldType))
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

            switch (kind)
            {
                case StateKind.Array:
                    return CopyArray((Array)source, map);
                case StateKind.List:
                    return CopyList((IList)source, type, map);
                case StateKind.Dictionary:
                    return CopyDictionary((IDictionary)source, type, map);
                case StateKind.Object:
                    object instance = RuntimeHelpers.GetUninitializedObject(type);
                    map[source] = instance;
                    foreach (FieldInfo field in _shape.FieldsOf(type))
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
            if (_shape.IsPlain(element))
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

        static Dictionary<object, object> NewMap() => new Dictionary<object, object>(ReferenceIdentity.Instance);
    }
}
