using System;
using System.Collections.Generic;
using System.Reflection;
using Spatium.Core.Simulation;

namespace Spatium.Meta.Saves
{
    /// <summary>One field of a state type and its name in a save.</summary>
    public readonly struct StateField
    {
        public StateField(FieldInfo info, string name)
        {
            Info = info;
            Name = name;
        }

        public FieldInfo Info { get; }

        /// <summary>The field's name in the file: an auto-property's backing field by the property's name; a name a base type repeats as <c>name@Base</c>.</summary>
        public string Name { get; }
    }

    /// <summary>
    /// The fields of a state type as the save names them (S6 T5): <see cref="IStateShape.FieldsOf"/>'s list and order, an auto-property's
    /// backing field <c>&lt;Amount&gt;k__BackingField</c> written as <c>Amount</c>, a base type's field whose name a derived type repeats
    /// qualified as <c>name@BaseType</c>. Also the type's fingerprint (its name and its fields' names and types, in order) for the header's
    /// schema. Thread-safe (locked caches).
    /// </summary>
    public sealed class StateFieldMap
    {
        const string BackingPrefix = "<", BackingSuffix = ">k__BackingField";

        readonly IStateShape _shape;
        readonly StateTypeNames _names;
        readonly object _gate = new object();
        readonly Dictionary<Type, StateField[]> _fields = new Dictionary<Type, StateField[]>();
        readonly Dictionary<Type, Dictionary<string, FieldInfo>> _byName = new Dictionary<Type, Dictionary<string, FieldInfo>>();
        readonly Dictionary<Type, ConstructorInfo> _constructors = new Dictionary<Type, ConstructorInfo>();

        public StateFieldMap(IStateShape shape, StateTypeNames names)
        {
            _shape = shape;
            _names = names;
        }

        /// <summary>The fields written for <paramref name="type"/>, in order.</summary>
        public IReadOnlyList<StateField> FieldsOf(Type type)
        {
            lock (_gate)
            {
                return FieldsLocked(type);
            }
        }

        /// <summary>The field a save's name stands for in <paramref name="type"/>; false for a field this build does not have.</summary>
        public bool TryGetField(Type type, string name, out FieldInfo field)
        {
            lock (_gate)
            {
                if (!_byName.TryGetValue(type, out Dictionary<string, FieldInfo> byName))
                {
                    byName = new Dictionary<string, FieldInfo>(StringComparer.Ordinal);
                    foreach (StateField f in FieldsLocked(type))
                    {
                        byName[f.Name] = f.Info;
                    }

                    _byName[type] = byName;
                }

                return byName.TryGetValue(name, out field);
            }
        }

        /// <summary>
        /// A new instance of a state class or struct to read fields into, through its parameterless constructor (public or not), so a field a
        /// save lacks keeps the constructor's default. Every state class has one (S6 gate-4 S4; the state-graph guard test fails on one
        /// without); a class without is refused (<see cref="SaveFormatException"/>), never built uninitialised.
        /// </summary>
        public object NewInstance(Type type)
        {
            if (type.IsValueType)
            {
                return Activator.CreateInstance(type);
            }

            ConstructorInfo constructor;
            lock (_gate)
            {
                if (!_constructors.TryGetValue(type, out constructor))
                {
                    constructor = type.GetConstructor(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null);
                    _constructors[type] = constructor;
                }
            }

            if (constructor == null)
            {
                throw new SaveFormatException($"{type.Name} has no parameterless constructor to read into");
            }

            return constructor.Invoke(null);
        }

        /// <summary>The type's line in the schema fingerprint: <c>Name{field:type;…}</c>.</summary>
        public string Fingerprint(Type type)
        {
            var line = new System.Text.StringBuilder(_names.NameOf(type)).Append('{');
            foreach (StateField field in FieldsOf(type))
            {
                line.Append(field.Name).Append(':').Append(Describe(field.Info.FieldType)).Append(';');
            }

            return line.Append('}').ToString();
        }

        /// <summary>A field's declared type in the fingerprint: the save's name when it has one, else the CLR's (interfaces, read-only lists).</summary>
        string Describe(Type type)
        {
            try
            {
                return _names.NameOf(type);
            }
            catch (NotSupportedException)
            {
                return type.FullName ?? type.Name;
            }
        }

        StateField[] FieldsLocked(Type type)
        {
            if (_fields.TryGetValue(type, out StateField[] fields))
            {
                return fields;
            }

            IReadOnlyList<FieldInfo> infos = _shape.FieldsOf(type);
            fields = new StateField[infos.Count];
            var used = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < infos.Count; i++)
            {
                string name = Plain(infos[i].Name);
                if (!used.Add(name))
                {
                    name = name + "@" + infos[i].DeclaringType.Name;
                    used.Add(name);
                }

                fields[i] = new StateField(infos[i], name);
            }

            _fields[type] = fields;
            return fields;
        }

        static string Plain(string name) =>
            name.StartsWith(BackingPrefix, StringComparison.Ordinal) && name.EndsWith(BackingSuffix, StringComparison.Ordinal)
                ? name.Substring(1, name.Length - BackingPrefix.Length - BackingSuffix.Length)
                : name;
    }
}
