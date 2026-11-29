namespace Spatium.Core.OrbitalAssets
{
    /// <summary>The one writer of the orbital assets: issues ids, adds and removes records, and takes a loaded state.</summary>
    public interface IOrbitalAssetRegistry : IOrbitalAssetReader
    {
        /// <summary>
        /// Issues <paramref name="count"/> consecutive fresh ids and returns the first (the rest by <see cref="OrbitalAssetId.Offset"/>).
        /// </summary>
        OrbitalAssetId Reserve(int count);

        /// <summary>Adds a record whose id was issued by <see cref="Reserve"/> and is not held yet; throws otherwise.</summary>
        void Add(OrbitalAssetRecord record);

        /// <summary>Removes the record with this id (deorbited, lost); false when there is none.</summary>
        bool Remove(OrbitalAssetId id);

        /// <summary>Replaces everything with a loaded state's contents (its records and its id sequence).</summary>
        void Restore(OrbitalAssetRegistryState saved);
    }
}
