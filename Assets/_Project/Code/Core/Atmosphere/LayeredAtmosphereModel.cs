using System.Collections.Generic;
using Spatium.Core.Bodies;

namespace Spatium.Core.Atmosphere
{
    /// <summary>
    /// The reference <see cref="IAtmosphereModel"/>: each body's <see cref="AtmosphereDefinition"/> evaluated by its
    /// <see cref="AtmosphereProfile"/> (built once here; lookups by id only, never iterated in a step).
    /// </summary>
    public sealed class LayeredAtmosphereModel : IAtmosphereModel
    {
        readonly Dictionary<BodyId, AtmosphereProfile> _profiles = new Dictionary<BodyId, AtmosphereProfile>();

        public LayeredAtmosphereModel(IBodyCatalog catalog)
        {
            IReadOnlyList<CelestialBodyDefinition> bodies = catalog.Bodies;
            for (int i = 0; i < bodies.Count; i++)
            {
                if (bodies[i].Atmosphere.HasAtmosphere)
                {
                    _profiles.Add(bodies[i].Id, new AtmosphereProfile(bodies[i].Atmosphere));
                }
            }
        }

        public AtmosphereSample At(BodyId body, double altitude) =>
            _profiles.TryGetValue(body, out AtmosphereProfile profile) ? profile.At(altitude) : AtmosphereSample.Vacuum;
    }
}
