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
        [Tooltip("The material of the body's near-surface terrain patches (bodies with height data); none for the others.")]
        [SerializeField] Material _surfaceMaterial;
        [Tooltip("The body's geometric albedo (fraction of sunlight a full disc returns toward the Sun): how bright it lights a " +
                 "companion's night side (Moon 0.12, Earth 0.434).")]
        [SerializeField, Range(0f, 1f)] float _geometricAlbedo;
        [Tooltip("The colour of the sunlight it reflects (linear, luminance ≈ 1): the Earth's is bluer than the Sun's (Rayleigh, the sea); the Moon's a little redder.")]
        [SerializeField] Color _reflectedColour = Color.white;
        [Tooltip("Loose rocks drawn on the body's ground near the camera (procedural meshes from the builder); none for bodies without.")]
        [SerializeField] Mesh[] _rockMeshes = System.Array.Empty<Mesh>();
        [SerializeField] Material _rockMaterial;
        [Tooltip("The camera's bloom intensity under this sky (negative: the volume's own, the Earth's). Without air only the " +
                 "lens's veiling glare: the Sun's disc is ~10⁵ times the metered white there, so the air's bloom would wash the frame.")]
        [SerializeField] float _bloomIntensity = -1f;
        [Tooltip("The camera's bloom scatter under this sky (negative: the volume's own).")]
        [SerializeField] float _bloomScatter = -1f;

        /// <summary>A <c>Spatium/Sky/PlanetSky</c> material.</summary>
        public Material PlanetMaterial => _planetMaterial;

        /// <summary>1 = Earth's atmosphere, 0 = airless.</summary>
        public float AirDensity => _airDensity;

        /// <summary>Whether HDRP volumetric clouds are drawn near this body's surface.</summary>
        public bool VolumetricClouds => _volumetricClouds;

        /// <summary>The terrain patches' material (null for a body without height data).</summary>
        public Material SurfaceMaterial => _surfaceMaterial;

        /// <summary>The body's rock shapes (empty: no rocks).</summary>
        public System.Collections.Generic.IReadOnlyList<Mesh> RockMeshes => _rockMeshes ?? System.Array.Empty<Mesh>();

        /// <summary>The rocks' material.</summary>
        public Material RockMaterial => _rockMaterial;

        /// <summary>Bloom intensity under this sky; negative for the volume's own.</summary>
        public float BloomIntensity => _bloomIntensity;

        /// <summary>Bloom scatter under this sky; negative for the volume's own.</summary>
        public float BloomScatter => _bloomScatter;

        /// <summary>Geometric albedo of the whole disc, 0–1.</summary>
        public float GeometricAlbedo => _geometricAlbedo;

        public Color ReflectedColour => _reflectedColour;
    }
}
