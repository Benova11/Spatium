using System;
using System.Collections.Generic;

namespace Spatium.Meta.Saves
{
    /// <summary>
    /// The engine-side sections' value types a flight save may carry (S6 gate-4 N3; listed once, in the composition root): with the state's
    /// root types, the set a save's reader may resolve a named type from (<see cref="StateTypeReach"/>).
    /// </summary>
    public sealed class SaveSectionTypes
    {
        readonly Type[] _types;

        public SaveSectionTypes(IReadOnlyList<Type> types)
        {
            _types = new Type[types?.Count ?? 0];
            for (int i = 0; i < _types.Length; i++)
            {
                _types[i] = types[i] ?? throw new ArgumentNullException(nameof(types));
            }
        }

        /// <summary>No sections with types of Spatium's own (a list of strings needs none).</summary>
        public static SaveSectionTypes None { get; } = new SaveSectionTypes(Array.Empty<Type>());

        public IReadOnlyList<Type> Types => _types;
    }
}
