using Spatium.Core.Bodies;

namespace Spatium.Gameplay.Sky
{
    /// <summary>What the sky draws (see <see cref="ISkyBodySelection"/>): its planet, the sphere radius it draws it at, and the companion body.</summary>
    public readonly struct SkyBodies
    {
        public SkyBodies(BodyId planet, double planetRadius, BodyId companion)
        {
            Planet = planet;
            PlanetRadius = planetRadius;
            Companion = companion;
        }

        /// <summary>The body drawn as the sky's planet (HDRP's physically based sky, ADR-0021).</summary>
        public BodyId Planet { get; }

        /// <summary>The radius of the sky's ground sphere, m: the datum, or under the lowest ground while terrain patches draw the body.</summary>
        public double PlanetRadius { get; }

        /// <summary>The other body drawn in the sky with its own textures (the Earth from the Moon, the Moon from the Earth); none for the Sun.</summary>
        public BodyId Companion { get; }
    }
}
