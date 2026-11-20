using UnityEngine;

namespace Spatium.Services.Rendering
{
    /// <summary>
    /// One graphics quality tier as data (rules §13: quality scales by data, never by <c>if (highEnd)</c>): the HDRP features
    /// and budgets a tier selects. Applied by <see cref="IGraphicsQualityService"/>; nothing else reads these numbers.
    /// </summary>
    [CreateAssetMenu(menuName = "Spatium/Config/Graphics Quality Tier", fileName = "GraphicsQualityTier")]
    public sealed class GraphicsQualityTier : ScriptableObject
    {
        [Tooltip("Shadow map resolution of the sun's directional light, texels per side.")]
        [SerializeField] int _sunShadowResolution = 4096;
        [Tooltip("Farthest distance from the camera that casts shadows, metres.")]
        [SerializeField] float _maxShadowDistance = 1400f;
        [Tooltip("Whether the near-surface volumetric cloud layer may be drawn (the planet shader's painted layer stands in when not).")]
        [SerializeField] bool _volumetricClouds = true;
        [Tooltip("Terrain detail: a terrain patch splits while its edge is longer than this many metres per metre of distance from the " +
                 "camera (a cell's angle is this over the patch's cells per side).")]
        [SerializeField] double _terrainSplitRatio = 0.3;

        public int SunShadowResolution => _sunShadowResolution;
        public double TerrainSplitRatio => _terrainSplitRatio;
        public float MaxShadowDistance => _maxShadowDistance;
        public bool VolumetricClouds => _volumetricClouds;
    }
}
