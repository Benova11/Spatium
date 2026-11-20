using UnityEngine;

namespace Spatium.Services.Rendering
{
    /// <summary>How one celestial body looks when it is the sky's planet (ADR-0021). Rendering data only — its size and motion come from the body definition.</summary>
    [CreateAssetMenu(menuName = "Spatium/Rendering/Sky Planet Profile", fileName = "SkyPlanetProfile")]
    public sealed class SkyPlanetProfile : ScriptableObject
    {
        [SerializeField] Material _planetMaterial;
        [SerializeField, Range(0f, 1f)] float _airDensity = 1f;
        [SerializeField] bool _volumetricClouds;

        /// <summary>A <c>Spatium/Sky/PlanetSky</c> material.</summary>
        public Material PlanetMaterial => _planetMaterial;

        /// <summary>1 = Earth's atmosphere, 0 = airless.</summary>
        public float AirDensity => _airDensity;

        /// <summary>Whether HDRP volumetric clouds are drawn near this body's surface.</summary>
        public bool VolumetricClouds => _volumetricClouds;
    }
}
