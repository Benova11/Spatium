namespace Spatium.Gameplay.Assembly
{
    /// <summary>
    /// Creates and recycles the hall's views — placed parts, ghost parts, node markers — from pools (rules §7: no scattered
    /// Instantiate/Destroy). Part art comes from <c>IPartVisualLibrary</c>, the same prefabs as flight.
    /// </summary>
    public interface IAssemblyViewFactory
    {
        AssemblyPartView AcquirePart(string partId, int instanceId);

        void ReleasePart(AssemblyPartView view);

        GhostPartView AcquireGhost(string partId);

        void ReleaseGhost(GhostPartView view);

        NodeMarkerView AcquireMarker();

        void ReleaseMarker(NodeMarkerView view);
    }
}
