namespace Spatium.Gameplay.Map
{
    /// <summary>The paths the plan layer drew this frame, sampled and projected (read by the layers drawn over them: the shadow and LOS rails).</summary>
    public interface IMapDrawnPaths
    {
        /// <summary>The plan: the current path, then the planned patches after each node.</summary>
        MapPathSamples Plan { get; }

        /// <summary>The unburnt current path, drawn only while a node exists (empty otherwise).</summary>
        MapPathSamples Unburnt { get; }
    }
}
