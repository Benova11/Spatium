using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;

namespace Spatium.Core.Simulation
{
    /// <summary>
    /// A bit-exact hash of an object graph of simulation state or definitions, walked as the copier and the save walk it
    /// (<see cref="IStateShape"/>): the one hash behind the determinism and save-continuity proofs and the save's content manifest.
    /// </summary>
    public interface IStateHasher
    {
        /// <summary>The hash of everything reachable from <paramref name="root"/>.</summary>
        ulong Hash(object root);

        /// <summary>The hash of everything reachable from each of <paramref name="roots"/>, in order, through one identity map.</summary>
        ulong Hash(IReadOnlyList<object> roots);
    }

    /// <summary>
    /// The reference <see cref="IStateHasher"/> (S6 gate-4 S1; the walk moved here from the save's content hasher, so both use one
    /// implementation): FNV-1a 64 over every field <see cref="IStateShape.FieldsOf"/> lists — doubles by their bits, strings by their
    /// characters, enums and integers by value, lists, arrays and dictionaries in order (with their count), the runtime type's name where it
    /// differs from the declared one. A hash of <b>values</b>, not of sharing: an object reached twice is hashed twice, and only a cycle (an
    /// object reached again inside itself) is written as a back-reference, by its depth on the path. Deterministic for one build; any change of
    /// a number, a name or a shape changes it. Thread-safe on distinct calls; allocates (diagnostics, tests, the save's manifest — not per step).
    /// <para>
    /// As the continuity hash of a flight (<see cref="Hash(IReadOnlyList{object})"/> over the restore's roots — the universe state and the
    /// control inputs; or the universe alone), it covers exactly what a checkpoint copies and a save writes: every vehicle's pose, commands,
    /// program memory, recovery, thermal and systems records and every module state, the reference body, the flight plan, the mission record
    /// and the checkpoint memory, and the derived caches on a vehicle (forces, mass, topology, exposure, loads, ground contact, the coast
    /// anchor), which a checkpoint and a save carry bit for bit too — a difference there is a difference in what the next step computes.
    /// Deliberately left out: <b>which objects are shared</b>. State holds immutable values shared with statics (the empty flight plan, the
    /// passive module state, empty arrays); a loaded flight holds the file's copies of them, and what it creates after the load shares the
    /// statics again, so sharing differs from the uninterrupted flight by construction while every value is the same (the copier and the save
    /// keep the sharing they are given; their own tests prove it). Not in the roots, so not in the hash: the checkpoint store itself (the
    /// snapshots held, on disk or in memory), the coordinator's carry (a save writes it beside the state) and the engine-side sections.
    /// </para>
    /// </summary>
    public sealed class StateHasher : IStateHasher
    {
        const ulong Offset = 14695981039346656037UL, Prime = 1099511628211UL;

        readonly IStateShape _shape;

        public StateHasher(IStateShape shape)
        {
            _shape = shape ?? throw new ArgumentNullException(nameof(shape));
        }

        public ulong Hash(object root)
        {
            var walk = new Walk(_shape);
            walk.Value(root, typeof(object));
            return walk.Hash;
        }

        public ulong Hash(IReadOnlyList<object> roots)
        {
            var walk = new Walk(_shape);
            for (int i = 0; i < roots.Count; i++)
            {
                walk.Value(roots[i], typeof(object));
            }

            return walk.Hash;
        }

        sealed class Walk
        {
            readonly IStateShape _shape;

            // The objects on the path from the root to the value being walked, by depth (cycle detection only).
            readonly Dictionary<object, int> _path = new Dictionary<object, int>(ReferenceIdentity.Instance);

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

                if (Scalar(value, type))
                {
                    return;
                }

                bool tracked = !type.IsValueType;
                if (tracked)
                {
                    if (_path.TryGetValue(value, out int depth))
                    {
                        // A cycle: back to the object that many levels up the path.
                        Byte(1);
                        Long(_path.Count - depth);
                        return;
                    }

                    _path[value] = _path.Count;
                }

                Compound(value, type);
                if (tracked)
                {
                    _path.Remove(value);
                }
            }

            void Compound(object value, Type type)
            {
                StateKind kind = _shape.KindOf(type);
                if (kind == StateKind.Object || kind == StateKind.Struct || (kind == StateKind.Shared && type.IsValueType))
                {
                    foreach (FieldInfo field in _shape.FieldsOf(type))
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
