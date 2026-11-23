using System;
using System.Collections.Generic;
using System.Reflection;
using Spatium.Core.Flight;
using Spatium.Core.Simulation;

namespace Spatium.Tests.EditMode.Core.Support
{
    /// <summary>
    /// Every field type reachable from the simulation's state roots (the universe state and the control inputs): declared types, element
    /// and type arguments unwrapped, and every concrete Core type assignable to a declared interface or abstract base. The state-graph guards
    /// walk it — the copier's (nothing aliased in a checkpoint) and the save codec's (nothing a save cannot write; S6 T5).
    /// </summary>
    public static class StateGraphWalk
    {
        /// <summary>One field of a state type and a concrete type it may hold.</summary>
        public readonly struct Reach
        {
            public Reach(Type owner, FieldInfo field, Type type, StateKind kind)
            {
                Owner = owner;
                Field = field;
                Type = type;
                Kind = kind;
            }

            public Type Owner { get; }
            public FieldInfo Field { get; }
            public Type Type { get; }
            public StateKind Kind { get; }

            public override string ToString() => $"{Owner.Name}.{Field.Name}: {Type}";
        }

        /// <summary>Every (field, reachable type) pair from the roots, and the state types visited.</summary>
        public static List<Reach> From(IStateShape shape, out HashSet<Type> visited)
        {
            Type[] core = typeof(UniverseState).Assembly.GetTypes();
            visited = new HashSet<Type>();
            var reaches = new List<Reach>();
            var pending = new Queue<Type>(new[] { typeof(UniverseState), typeof(ControlInputBuffer) });
            while (pending.Count > 0)
            {
                Type type = pending.Dequeue();
                if (!visited.Add(type))
                {
                    continue;
                }

                foreach (FieldInfo field in shape.FieldsOf(type))
                {
                    foreach (Type reached in Reached(field.FieldType, core))
                    {
                        StateKind kind = shape.KindOf(reached);
                        reaches.Add(new Reach(type, field, reached, kind));
                        if (kind == StateKind.Object || kind == StateKind.Struct || (kind == StateKind.Shared && IsCompound(reached)))
                        {
                            pending.Enqueue(reached);
                        }
                    }
                }
            }

            return reaches;
        }

        /// <summary>A plain struct of Spatium's (walked for its fields too: the save writes them one by one).</summary>
        static bool IsCompound(Type type) => type.IsValueType && !type.IsPrimitive && !type.IsEnum && type != typeof(decimal);

        /// <summary>The concrete types a field of <paramref name="declared"/> may hold: element and type arguments unwrapped, interfaces and abstract bases expanded to Core's implementations.</summary>
        static IEnumerable<Type> Reached(Type declared, Type[] core)
        {
            if (declared.IsArray)
            {
                yield return declared;
                foreach (Type t in Reached(declared.GetElementType(), core)) yield return t;
                yield break;
            }

            if (declared.IsGenericType && (declared.GetGenericTypeDefinition() == typeof(List<>) || declared.GetGenericTypeDefinition() == typeof(Dictionary<,>)))
            {
                yield return declared;
                foreach (Type argument in declared.GetGenericArguments())
                foreach (Type t in Reached(argument, core))
                    yield return t;
                yield break;
            }

            if (declared.IsGenericType && declared.GetGenericTypeDefinition() == typeof(IReadOnlyList<>))
            {
                // A read-only list field holds a List<T> or a T[] at run time (TouchdownReport.Legs): both are walked.
                foreach (Type t in Reached(typeof(List<>).MakeGenericType(declared.GetGenericArguments()), core)) yield return t;
                yield break;
            }

            if (declared.IsInterface || declared.IsAbstract)
            {
                foreach (Type t in core)
                {
                    if (!t.IsAbstract && !t.IsInterface && declared.IsAssignableFrom(t) && !t.IsGenericTypeDefinition && IsStateType(t))
                    {
                        yield return t;
                    }
                }

                yield break;
            }

            yield return declared;
        }

        /// <summary>A Core type that state holds (module states and the like), not a service that merely implements a read interface.</summary>
        static bool IsStateType(Type type) => !type.Name.EndsWith("Definition", StringComparison.Ordinal);
    }
}
