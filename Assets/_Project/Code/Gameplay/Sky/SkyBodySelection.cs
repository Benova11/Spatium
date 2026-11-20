using System.Collections.Generic;
using Spatium.Core.Bodies;
using Spatium.Gameplay.Terrain;

namespace Spatium.Gameplay.Sky
{
    /// <inheritdoc cref="ISkyBodySelection"/>
    public sealed class SkyBodySelection : ISkyBodySelection
    {
        readonly IBodyCatalog _bodies;
        readonly ITerrainActivation _terrain;

        public SkyBodySelection(IBodyCatalog bodies, ITerrainActivation terrain)
        {
            _bodies = bodies;
            _terrain = terrain;
        }

        public SkyBodies Select(BodyId originBody, double altitude) =>
            new SkyBodies(originBody, _terrain.SkyGroundRadius(originBody, altitude), CompanionOf(originBody));

        BodyId CompanionOf(BodyId planet)
        {
            IReadOnlyList<BodyId> children = _bodies.ChildrenOf(planet);
            if (children.Count > 0)
            {
                return children[0];
            }

            // A moon looks back at its planet; a planet of the Sun without moons has no companion (the Sun is its own light).
            CelestialBodyDefinition definition = _bodies.Get(planet);
            return definition.Parent.IsNone || definition.Parent == _bodies.Root ? BodyId.None : definition.Parent;
        }
    }
}
