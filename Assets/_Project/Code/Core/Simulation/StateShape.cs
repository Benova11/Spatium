using System;
using System.Collections.Generic;
using System.Reflection;

namespace Spatium.Core.Simulation
{
    /// <summary>How the state walkers (the copier, the save codec) treat a field's type.</summary>
    public enum StateKind
    {
        /// <summary>Not walkable: a state field of this type is a bug (the state-graph test fails on it).</summary>
        Unsupported = 0,

        /// <summary>Immutable: primitives, enums, strings, decimals, and structs with no reference fields at any depth.</summary>
        Shared = 1,

        /// <summary>A struct with reference fields: by value, its fields walked.</summary>
        Struct = 2,

        /// <summary>An array: element by element.</summary>
        Array = 3,

        /// <summary>A <c>List&lt;T&gt;</c>: through its public API.</summary>
        List = 4,

        /// <summary>A <c>Dictionary&lt;K,V&gt;</c>: through its public API, in enumeration order.</summary>
        Dictionary = 5,

        /// <summary>One of Spatium's classes (or an abstract base / interface whose instances are): field by field.</summary>
        Object = 6,
    }

    /// <summary>
    /// The one definition of what the simulation's state is made of (S6 T5): which types the state walkers accept and the instance fields
    /// they walk. The in-memory copier (<see cref="StateCopier"/>) and the save codec (Meta) both read it, so a field type one of them
    /// cannot handle fails the same state-graph guard test.
    /// </summary>
    public interface IStateShape
    {
        /// <summary>How a value whose type is <paramref name="type"/> is walked.</summary>
        StateKind KindOf(Type type);

        /// <summary>The instance fields of <paramref name="type"/> (its own and its base types', public and private), in a stable order.</summary>
        IReadOnlyList<FieldInfo> FieldsOf(Type type);

        /// <summary>True for a type shared by the copier: primitives, enums, strings, decimals, and structs with no reference fields.</summary>
        bool IsPlain(Type type);
    }

    /// <summary>
    /// The reference <see cref="IStateShape"/>: reflection over Spatium's own types (namespace <c>Spatium</c> or below), the BCL's
    /// <c>List&lt;T&gt;</c>, <c>Dictionary&lt;K,V&gt;</c> and arrays; anything else (a delegate, a reflection object, another library's
    /// class) is <see cref="StateKind.Unsupported"/>. Fields are listed derived type first, each type's in declaration order (the
    /// runtime's metadata order: stable for one build). Thread-safe (the save codec runs off the main thread): its caches are locked.
    /// Under IL2CPP the fields survive stripping by <c>Assets/_Project/Code/Core/link.xml</c>.
    /// </summary>
    public sealed class StateShape : IStateShape
    {
        const BindingFlags Fields = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
        const string Namespace = "Spatium";

        readonly object _gate = new object();
        readonly Dictionary<Type, FieldInfo[]> _fields = new Dictionary<Type, FieldInfo[]>();
        readonly Dictionary<Type, bool> _plain = new Dictionary<Type, bool>();

        public StateKind KindOf(Type type)
        {
            if (IsPlain(type))
            {
                return StateKind.Shared;
            }

            if (type.IsArray)
            {
                return StateKind.Array;
            }

            if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(List<>))
            {
                return StateKind.List;
            }

            if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(Dictionary<,>))
            {
                return StateKind.Dictionary;
            }

            if (!IsSpatiumType(type))
            {
                return StateKind.Unsupported;
            }

            return type.IsValueType ? StateKind.Struct : StateKind.Object;
        }

        public IReadOnlyList<FieldInfo> FieldsOf(Type type)
        {
            lock (_gate)
            {
                return FieldsOfLocked(type);
            }
        }

        public bool IsPlain(Type type)
        {
            if (type.IsPrimitive || type.IsEnum || type == typeof(string) || type == typeof(decimal))
            {
                return true;
            }

            if (!type.IsValueType)
            {
                return false;
            }

            lock (_gate)
            {
                return IsPlainLocked(type);
            }
        }

        /// <summary>A type of Spatium's own (namespace <c>Spatium</c> or below).</summary>
        static bool IsSpatiumType(Type type) =>
            type.Namespace != null && (type.Namespace == Namespace || type.Namespace.StartsWith(Namespace + ".", StringComparison.Ordinal));

        FieldInfo[] FieldsOfLocked(Type type)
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

        bool IsPlainLocked(Type type)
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

            // Provisional true breaks recursion through self-referencing structs (none today; the cache keeps it safe).
            _plain[type] = true;
            plain = true;
            foreach (FieldInfo field in FieldsOfLocked(type))
            {
                plain &= IsPlainLocked(field.FieldType);
            }

            _plain[type] = plain;
            return plain;
        }
    }
}
