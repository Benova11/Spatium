using Spatium.Core.Bodies;
using Spatium.Gameplay.Bodies;

namespace Spatium.Gameplay.Terrain
{
    /// <inheritdoc cref="ITerrainRelief"/>
    /// <remarks>Reads the body asset's <see cref="CelestialBodyAsset.LowestGround"/>, the home of that number.</remarks>
    public sealed class BodyTerrainRelief : ITerrainRelief
    {
        readonly IBodyPresentationCatalog _bodies;

        public BodyTerrainRelief(IBodyPresentationCatalog bodies)
        {
            _bodies = bodies;
        }

        public double LowestGround(BodyId body) => _bodies.Get(body).LowestGround;
    }
}
