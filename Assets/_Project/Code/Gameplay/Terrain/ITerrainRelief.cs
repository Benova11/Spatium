using Spatium.Core.Bodies;

namespace Spatium.Gameplay.Terrain
{
    /// <summary>How low a body's ground goes (its DEM's lowest point below the datum) — a bound the terrain's culling and the sky's sphere use.</summary>
    public interface ITerrainRelief
    {
        /// <summary>The lowest ground on <paramref name="body"/> relative to its reference radius, m (negative below the datum).</summary>
        double LowestGround(BodyId body);
    }
}
