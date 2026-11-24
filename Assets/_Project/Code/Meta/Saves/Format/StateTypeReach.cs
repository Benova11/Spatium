using System;
using System.Collections.Generic;
using System.Reflection;
using Spatium.Core.Simulation;

namespace Spatium.Meta.Saves
{
    /// <summary>
    /// The Spatium types a save may name (S6 gate-4 N3): every type reachable from the given roots by the state walk's fields
    /// (<see cref="IStateShape.FieldsOf"/>) — element and type arguments unwrapped, an interface or abstract base widened to the concrete
    /// types of its assembly and the roots' assemblies that implement it. A file naming any other type is refused, not resolved. Thread-safe
    /// (results cached under a lock, by the roots' names).
    /// </summary>
    public sealed class StateTypeReach
    {
        readonly IStateShape _shape;
        readonly object _gate = new object();
        readonly Dictionary<string, HashSet<Type>> _cache = new Dictionary<string, HashSet<Type>>(StringComparer.Ordinal);
        readonly Dictionary<Assembly, Type[]> _assemblyTypes = new Dictionary<Assembly, Type[]>();

        public StateTypeReach(IStateShape shape)
        {
            _shape = shape;
        }

        /// <summary>Every type reachable from <paramref name="roots"/> (the roots included). The set returned is shared: do not change it.</summary>
        public HashSet<Type> From(IReadOnlyList<Type> roots)
        {
            var key = new System.Text.StringBuilder();
            for (int i = 0; i < roots.Count; i++)
            {
                key.Append(roots[i].AssemblyQualifiedName).Append('|');
            }

            lock (_gate)
            {
                if (_cache.TryGetValue(key.ToString(), out HashSet<Type> known))
                {
                    return known;
                }

                var assemblies = new List<Assembly>();
                for (int i = 0; i < roots.Count; i++)
                {
                    if (!assemblies.Contains(roots[i].Assembly)) assemblies.Add(roots[i].Assembly);
                }

                var reached = new HashSet<Type>();
                var pending = new Queue<Type>(roots);
                while (pending.Count > 0)
                {
                    Type type = pending.Dequeue();
                    if (!reached.Add(type))
                    {
                        continue;
                    }

                    if (type.IsArray)
                    {
                        pending.Enqueue(type.GetElementType());
                        continue;
                    }

                    if (type.IsGenericType)
                    {
                        foreach (Type argument in type.GetGenericArguments()) pending.Enqueue(argument);
                        continue;
                    }

                    if (type.IsInterface || type.IsAbstract)
                    {
                        foreach (Type implementation in Implementations(type, assemblies)) pending.Enqueue(implementation);
                    }

                    if (type.IsPrimitive || type.IsEnum || type == typeof(string) || type == typeof(decimal) || _shape.KindOf(type) == StateKind.Unsupported)
                    {
                        continue;
                    }

                    foreach (FieldInfo field in _shape.FieldsOf(type))
                    {
                        pending.Enqueue(field.FieldType);
                    }
                }

                _cache[key.ToString()] = reached;
                return reached;
            }
        }

        IEnumerable<Type> Implementations(Type declared, List<Assembly> roots)
        {
            var seen = new List<Assembly>(roots);
            if (!seen.Contains(declared.Assembly)) seen.Add(declared.Assembly);
            foreach (Assembly assembly in seen)
            {
                foreach (Type type in TypesOf(assembly))
                {
                    if (!type.IsAbstract && !type.IsInterface && !type.IsGenericTypeDefinition && declared.IsAssignableFrom(type))
                    {
                        yield return type;
                    }
                }
            }
        }

        Type[] TypesOf(Assembly assembly)
        {
            if (!_assemblyTypes.TryGetValue(assembly, out Type[] types))
            {
                try
                {
                    types = assembly.GetTypes();
                }
                catch (ReflectionTypeLoadException exception)
                {
                    types = Array.FindAll(exception.Types, t => t != null);
                }

                _assemblyTypes[assembly] = types;
            }

            return types;
        }
    }
}
