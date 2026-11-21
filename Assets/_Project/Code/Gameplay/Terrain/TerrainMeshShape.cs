namespace Spatium.Gameplay.Terrain
{
    /// <summary>
    /// The shape every terrain patch mesh shares (immutable; from <see cref="TerrainSettings"/>): cells per side, how deep its
    /// skirts hang relative to a cell, how far its vertices look for the horizon toward the Sun, and the period the shader's procedural detail repeats at (the per-patch offset of the
    /// detail coordinate is a whole number of periods, so the detail is continuous across patches).
    /// </summary>
    public readonly struct TerrainMeshShape
    {
        public TerrainMeshShape(int resolution, double skirtPerCell, double detailPeriod, double horizonReach, double horizonStepGrowth,
            double horizonMargin)
        {
            HorizonMargin = horizonMargin;
            Resolution = resolution;
            SkirtPerCell = skirtPerCell;
            DetailPeriod = detailPeriod;
            HorizonReach = horizonReach;
            HorizonStepGrowth = horizonStepGrowth;
        }

        /// <summary>How far the horizon march looks toward the Sun, m (0: no horizon is baked; the ground is never self-shadowed).</summary>
        public double HorizonReach { get; }

        /// <summary>
        /// How far below its elevation at build time the Sun may sink before the patch is rebuilt, rad (the march need not find
        /// ground lower than that).
        /// </summary>
        public double HorizonMargin { get; }

        /// <summary>Each horizon step's length over the last's (&gt; 1).</summary>
        public double HorizonStepGrowth { get; }

        /// <summary>Cells along each side of a patch (vertices: resolution + 1).</summary>
        public int Resolution { get; }

        /// <summary>Skirt depth per metre of cell size (plus the sphere's sagitta over a cell).</summary>
        public double SkirtPerCell { get; }

        /// <summary>Period of the procedural surface detail, m (a power of two, so every detail cell size divides it).</summary>
        public double DetailPeriod { get; }

        /// <summary>Vertices per patch: the (n + 1)² grid and one skirt vertex under each of the 4n edge vertices.</summary>
        public int VertexCount => (Resolution + 1) * (Resolution + 1) + 4 * Resolution;
    }
}
