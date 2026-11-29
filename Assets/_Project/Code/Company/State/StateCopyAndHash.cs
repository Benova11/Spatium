using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;

namespace Spatium.Company.State
{
    /// <summary>A deep copy of the company state: commands are applied to a copy, so a refusal leaves the original untouched.</summary>
    public interface ICompanyStateCopier
    {
        CompanyState Copy(CompanyState state);

        /// <summary>A deep copy of any part of the state (a record handed to a reader, so the reader's copy cannot change the game).</summary>
        T CopyOf<T>(T value) where T : class;
    }

    /// <summary>A stable hash of the company state: same seed and same commands give the same hash (the determinism and golden-run proofs).</summary>
    public interface ICompanyStateHasher
    {
        /// <summary>Bit-exact: doubles by their bits. Same build, same seed, same commands → same hash.</summary>
        ulong Hash(CompanyState state);

        /// <summary>
        /// The same walk with every double rounded to the nearest <paramref name="quantum"/> first: a fingerprint that survives the last-bit
        /// differences of <c>Math.Log</c>/<c>Exp</c>/<c>Pow</c> between runtimes (Unity's and .NET's), for golden runs checked in both.
        /// </summary>
        ulong RoundedHash(CompanyState state, double quantum);
    }

    /// <summary>
    /// Walks the state's public instance fields in ordinal name order (not declaration order, which reflection does not promise):
    /// classes, <see cref="List{T}"/>, strings, enums and primitives — the only shapes the state is made of. The copy is by value
    /// (no sharing); the hash is FNV-1a 64 over doubles' bits, integers, enum values, strings' code units and list counts —
    /// the same pattern as Core's <c>StateHasher</c>, written here so Company does not reference Core.
    /// </summary>
    public sealed class CompanyStateWalker : ICompanyStateCopier, ICompanyStateHasher
    {
        const ulong Offset = 14695981039346656037UL, Prime = 1099511628211UL;

        readonly Dictionary<Type, FieldInfo[]> _fields = new Dictionary<Type, FieldInfo[]>();

        public CompanyState Copy(CompanyState state) => (CompanyState)CopyValue(state, typeof(CompanyState));

        public T CopyOf<T>(T value) where T : class => (T)CopyValue(value, typeof(T));

        public ulong Hash(CompanyState state)
        {
            var h = Offset;
            HashValue(state, 0, ref h);
            return h;
        }

        public ulong RoundedHash(CompanyState state, double quantum)
        {
            var h = Offset;
            HashValue(state, quantum, ref h);
            return h;
        }

        FieldInfo[] FieldsOf(Type type)
        {
            lock (_fields)
            {
                if (_fields.TryGetValue(type, out var known))
                    return known;
                var fields = type.GetFields(BindingFlags.Public | BindingFlags.Instance);
                Array.Sort(fields, (a, b) => string.CompareOrdinal(a.Name, b.Name));
                _fields[type] = fields;
                return fields;
            }
        }

        static bool IsLeaf(Type t) => t.IsPrimitive || t.IsEnum || t == typeof(string) || t == typeof(decimal);

        object CopyValue(object value, Type declared)
        {
            if (value == null)
                return null;
            var type = value.GetType();
            if (IsLeaf(type))
                return value;
            if (value is IList list)
            {
                var copy = (IList)Activator.CreateInstance(type);
                var element = type.IsGenericType ? type.GetGenericArguments()[0] : typeof(object);
                foreach (var item in list)
                    copy.Add(CopyValue(item, element));
                return copy;
            }
            var target = Activator.CreateInstance(type);
            foreach (var f in FieldsOf(type))
                f.SetValue(target, CopyValue(f.GetValue(value), f.FieldType));
            return target;
        }

        void HashValue(object value, double quantum, ref ulong h)
        {
            if (value == null)
            {
                Mix(ref h, 0xFF);
                return;
            }
            var type = value.GetType();
            switch (value)
            {
                case double d:
                    if (quantum > 0)
                        d = Math.Round(d / quantum) * quantum + 0.0;
                    Mix64(ref h, (ulong)BitConverter.DoubleToInt64Bits(d));
                    return;
                case float f:
                    Mix64(ref h, (ulong)BitConverter.DoubleToInt64Bits(f));
                    return;
                case bool b:
                    Mix(ref h, b ? 1u : 0u);
                    return;
                case string s:
                    Mix64(ref h, (ulong)s.Length);
                    for (var i = 0; i < s.Length; i++)
                        Mix(ref h, s[i]);
                    return;
            }
            if (type.IsEnum || type.IsPrimitive)
            {
                Mix64(ref h, unchecked((ulong)Convert.ToInt64(value)));
                return;
            }
            if (value is IList list)
            {
                Mix64(ref h, (ulong)list.Count);
                foreach (var item in list)
                    HashValue(item, quantum, ref h);
                return;
            }
            foreach (var f in FieldsOf(type))
                HashValue(f.GetValue(value), quantum, ref h);
        }

        static void Mix(ref ulong h, uint v)
        {
            unchecked
            {
                for (var i = 0; i < 4; i++)
                {
                    h ^= (byte)(v >> (8 * i));
                    h *= Prime;
                }
            }
        }

        static void Mix64(ref ulong h, ulong v)
        {
            Mix(ref h, (uint)v);
            Mix(ref h, (uint)(v >> 32));
        }
    }
}
