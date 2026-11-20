namespace Spatium.Core.Assembly
{
    /// <summary>What a <see cref="DesignPlacement"/> places (stable values).</summary>
    public enum PlacementKind
    {
        /// <summary>A catalogue part as the root of an empty hall.</summary>
        Root = 0,
        /// <summary>A catalogue part on the floor as a new loose sub-assembly.</summary>
        Loose = 1,
        /// <summary>A catalogue part at a node, with symmetry copies.</summary>
        Part = 2,
        /// <summary>A catalogue engine filling every free position of a mount's engine ring.</summary>
        EngineCluster = 3,
        /// <summary>A placed sub-assembly (loose or lifted) re-attached at a node, with symmetry copies.</summary>
        SubAssembly = 4,
    }
}
