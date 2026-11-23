using System;
using System.Collections.Generic;
using System.Reflection;
using Spatium.Core.Simulation;

namespace Spatium.Meta.Saves
{
    /// <summary>
    /// The save's names for types (S6 T5): a Spatium type by its full name (<c>Spatium.Core.Vehicles.TankModuleState</c>, nested types with
    /// <c>+</c>), the BCL's as <c>double</c>, <c>int</c>, …, <c>T[]</c>, <c>List&lt;T&gt;</c>, <c>Dictionary&lt;K,V&gt;</c> — no assembly
    /// names or versions, so a name means the same in the editor, Mono and IL2CPP. Reading resolves only types the state walker accepts
    /// (<see cref="IStateShape"/>: never an arbitrary type named by a file). Thread-safe (locked caches).
    /// </summary>
    public sealed class StateTypeNames
    {
        static readonly KeyValuePair<string, Type>[] Primitives =
        {
            new KeyValuePair<string, Type>("double", typeof(double)), new KeyValuePair<string, Type>("float", typeof(float)),
            new KeyValuePair<string, Type>("int", typeof(int)), new KeyValuePair<string, Type>("long", typeof(long)),
            new KeyValuePair<string, Type>("bool", typeof(bool)), new KeyValuePair<string, Type>("string", typeof(string)),
            new KeyValuePair<string, Type>("byte", typeof(byte)), new KeyValuePair<string, Type>("sbyte", typeof(sbyte)),
            new KeyValuePair<string, Type>("short", typeof(short)), new KeyValuePair<string, Type>("ushort", typeof(ushort)),
            new KeyValuePair<string, Type>("uint", typeof(uint)), new KeyValuePair<string, Type>("ulong", typeof(ulong)),
            new KeyValuePair<string, Type>("char", typeof(char)), new KeyValuePair<string, Type>("decimal", typeof(decimal)),
        };

        readonly IStateShape _shape;
        readonly object _gate = new object();
        readonly Dictionary<Type, string> _names = new Dictionary<Type, string>();
        readonly Dictionary<string, Type> _types = new Dictionary<string, Type>(StringComparer.Ordinal);

        public StateTypeNames(IStateShape shape)
        {
            _shape = shape;
        }

        /// <summary>The save's name for <paramref name="type"/>.</summary>
        public string NameOf(Type type)
        {
            lock (_gate)
            {
                if (_names.TryGetValue(type, out string name))
                {
                    return name;
                }

                name = Compose(type);
                _names[type] = name;
                return name;
            }
        }

        /// <summary>The type a save's name stands for; false when it names nothing this build has, or a type the state may not hold.</summary>
        public bool TryResolve(string name, out Type type)
        {
            type = null;
            if (string.IsNullOrEmpty(name))
            {
                return false;
            }

            lock (_gate)
            {
                if (_types.TryGetValue(name, out type))
                {
                    return type != null;
                }
            }

            int at = 0;
            Type parsed = Parse(name, ref at);
            if (parsed != null && at != name.Length)
            {
                parsed = null;
            }

            lock (_gate)
            {
                _types[name] = parsed;
            }

            type = parsed;
            return type != null;
        }

        string Compose(Type type)
        {
            for (int i = 0; i < Primitives.Length; i++)
            {
                if (Primitives[i].Value == type)
                {
                    return Primitives[i].Key;
                }
            }

            if (type.IsArray)
            {
                if (type.GetArrayRank() != 1)
                {
                    throw new NotSupportedException($"the save writes one-dimensional arrays only: {type}");
                }

                return Compose(type.GetElementType()) + "[]";
            }

            if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(List<>))
            {
                return "List<" + Compose(type.GetGenericArguments()[0]) + ">";
            }

            if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(Dictionary<,>))
            {
                Type[] arguments = type.GetGenericArguments();
                return "Dictionary<" + Compose(arguments[0]) + "," + Compose(arguments[1]) + ">";
            }

            if (type.IsGenericType || _shape.KindOf(type) == StateKind.Unsupported)
            {
                throw new NotSupportedException($"the save does not write {type}");
            }

            return type.FullName;
        }

        Type Parse(string name, ref int at)
        {
            int start = at;
            while (at < name.Length && name[at] != '<' && name[at] != '>' && name[at] != ',' && name[at] != '[')
            {
                at++;
            }

            string head = name.Substring(start, at - start);
            Type type;
            if (at < name.Length && name[at] == '<')
            {
                at++;
                Type first = Parse(name, ref at);
                if (first == null)
                {
                    return null;
                }

                if (head == "List" && Expect(name, ref at, '>'))
                {
                    type = typeof(List<>).MakeGenericType(first);
                }
                else if (head == "Dictionary" && Expect(name, ref at, ','))
                {
                    Type second = Parse(name, ref at);
                    if (second == null || !Expect(name, ref at, '>'))
                    {
                        return null;
                    }

                    type = typeof(Dictionary<,>).MakeGenericType(first, second);
                }
                else
                {
                    return null;
                }
            }
            else
            {
                type = Simple(head);
                if (type == null)
                {
                    return null;
                }
            }

            while (at + 1 < name.Length && name[at] == '[' && name[at + 1] == ']')
            {
                at += 2;
                type = type.MakeArrayType();
            }

            return type;
        }

        Type Simple(string head)
        {
            for (int i = 0; i < Primitives.Length; i++)
            {
                if (Primitives[i].Key == head)
                {
                    return Primitives[i].Value;
                }
            }

            if (!head.StartsWith("Spatium.", StringComparison.Ordinal))
            {
                return null;
            }

            foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type type = assembly.GetType(head, false);
                if (type != null && !type.IsGenericTypeDefinition && _shape.KindOf(type) != StateKind.Unsupported)
                {
                    return type;
                }
            }

            return null;
        }

        static bool Expect(string name, ref int at, char c)
        {
            if (at < name.Length && name[at] == c)
            {
                at++;
                return true;
            }

            return false;
        }
    }
}
