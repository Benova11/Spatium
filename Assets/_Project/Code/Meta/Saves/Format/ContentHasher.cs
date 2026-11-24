using System.Globalization;
using Spatium.Core.Simulation;

namespace Spatium.Meta.Saves
{
    /// <summary>
    /// A data hash of a definition record (part, body, settings; S6 T5): Core's state walk (<see cref="IStateHasher"/>, the one
    /// implementation the continuity hash uses too) over every field reachable from the record, as 16 hex digits. Deterministic for one
    /// build's data; any change of a number, a name or a shape changes it. Thread-safe on distinct calls.
    /// </summary>
    public sealed class ContentHasher
    {
        readonly IStateHasher _hasher;

        public ContentHasher(IStateHasher hasher)
        {
            _hasher = hasher;
        }

        /// <summary>16 hex digits of <paramref name="record"/>'s hash.</summary>
        public string Hash(object record) => _hasher.Hash(record).ToString("x16", CultureInfo.InvariantCulture);
    }
}
