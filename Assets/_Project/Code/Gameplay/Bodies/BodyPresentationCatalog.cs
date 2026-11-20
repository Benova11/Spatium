using System.Collections.Generic;
using Spatium.Core.Bodies;

namespace Spatium.Gameplay.Bodies
{
    /// <inheritdoc />
    public sealed class BodyPresentationCatalog : IBodyPresentationCatalog
    {
        readonly Dictionary<string, CelestialBodyAsset> _byId = new Dictionary<string, CelestialBodyAsset>();

        public BodyPresentationCatalog(UniverseAsset universe)
        {
            for (int i = 0; i < universe.Bodies.Count; i++)
            {
                _byId[universe.Bodies[i].Id] = universe.Bodies[i];
            }
        }

        public CelestialBodyAsset Get(BodyId id) => _byId[id.Value];
    }
}
