using Spatium.Core.Bodies;

namespace Spatium.Core.Terrain
{
    /// <summary>
    /// The analytic ground of every body (spec §2, ADR-0020): a pure function of body and coordinates (and later the
    /// seed). The contact phase and the rendered terrain read the same function.
    /// </summary>
    public interface ITerrainModel
    {
        /// <summary>Ground height above the body's reference radius at <paramref name="where"/> (its altitude is ignored), m.</summary>
        double HeightAt(BodyId body, GeodeticCoordinate where);

        /// <summary>The kind of surface at <paramref name="where"/>.</summary>
        SurfaceKind KindAt(BodyId body, GeodeticCoordinate where);

        /// <summary>The highest ground anywhere on the body, m above the reference radius (the floor for analytic coasting).</summary>
        double MaxHeight(BodyId body);
    }
}
