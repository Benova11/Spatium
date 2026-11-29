using System.Collections.Generic;

namespace Spatium.Core.OrbitalAssets
{
    /// <summary>
    /// Every orbital asset there is (plain, serializable data; rules §9): the records in ascending id order, and the next id to issue.
    /// Written only by <see cref="IOrbitalAssetRegistry"/>. Hashable by <c>IStateHasher</c> and walkable by the state copier and the save
    /// codec like any state root; it is a root of its own, not part of <c>UniverseState</c> (assets are not simulated vehicles).
    /// </summary>
    public sealed class OrbitalAssetRegistryState
    {
        /// <summary>The records, ascending by id.</summary>
        public List<OrbitalAssetRecord> Records { get; private set; } = new List<OrbitalAssetRecord>();

        /// <summary>The next id to issue (ids start at 1 and are never reused).</summary>
        public int NextId { get; set; } = 1;
    }
}
