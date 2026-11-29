using System.Collections.Generic;

namespace Spatium.Core.OrbitalAssets
{
    /// <summary>Read-only view of the orbital assets (the map, the ephemeris, the company game's read models).</summary>
    public interface IOrbitalAssetReader
    {
        /// <summary>Every record, ascending by id. The list is live: read it when needed, don't keep it.</summary>
        IReadOnlyList<OrbitalAssetRecord> Records { get; }

        /// <summary>The record with this id, if there is one (a binary search).</summary>
        bool TryGet(OrbitalAssetId id, out OrbitalAssetRecord record);
    }
}
