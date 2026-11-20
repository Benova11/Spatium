namespace Spatium.Gameplay.Terrain
{
    /// <summary>
    /// Builds one terrain patch's mesh from a body's height field (pure and thread-safe: it reads only the job's immutable inputs
    /// and writes only the job's buffer). Every grid vertex lies on the Core ground: radius R + h(φ, λ) with h the same
    /// <c>BodyHeightField.Sample</c> the contact model reads, at the vertex's own latitude and longitude.
    /// </summary>
    public interface ITerrainPatchBuilder
    {
        /// <summary>Fills <paramref name="patch"/> (its job fields set) for <paramref name="shape"/>.</summary>
        void Build(TerrainPatchData patch, in TerrainMeshShape shape);
    }
}
