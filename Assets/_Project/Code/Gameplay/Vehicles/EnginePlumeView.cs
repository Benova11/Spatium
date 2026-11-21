using UnityEngine;

namespace Spatium.Gameplay.Vehicles
{
    /// <summary>
    /// One engine's exhaust plume. Passive: a level (0–1) and how far the plume has opened with the thinning air (0 at
    /// sea-level pressure, 1 in vacuum; decided by the presenter) are set on it. Its shape at both ends is authored data
    /// (written by the art import per engine class): the shader's expansion, and the vacuum plume's brightness and length
    /// relative to the sea-level one.
    /// </summary>
    public sealed class EnginePlumeView : MonoBehaviour
    {
        static readonly int IntensityId = Shader.PropertyToID("_Intensity");
        static readonly int LevelId = Shader.PropertyToID("_Level");
        static readonly int ExpansionId = Shader.PropertyToID("_Expansion");
        static readonly int LengthScaleId = Shader.PropertyToID("_LengthScale");
        static readonly int VacuumId = Shader.PropertyToID("_Vacuum");

        [SerializeField] Renderer _renderer;
        [SerializeField] Light _light;
        [SerializeField] float _fullIntensity = 1f;
        [SerializeField] float _fullLightIntensity;

        [Header("Ambient pressure (sea level → vacuum)")]
        [SerializeField] float _seaLevelExpansion = 0.25f;
        [SerializeField] float _vacuumExpansion = 1.6f;
        [Tooltip("Brightness in vacuum relative to sea level.")]
        [SerializeField] float _vacuumIntensity = 1f;
        [Tooltip("Length in vacuum relative to sea level.")]
        [SerializeField] float _vacuumLength = 1f;

        MaterialPropertyBlock _block;

        /// <param name="level">Spooled thrust level, 0..1.</param>
        /// <param name="expansion">How far the plume has opened with falling ambient pressure, 0 (sea level)..1 (vacuum).</param>
        public void SetOutput(float level, float expansion)
        {
            bool visible = level > 0.001f;
            if (_renderer.enabled != visible)
            {
                _renderer.enabled = visible;
            }

            if (_light != null)
            {
                _light.enabled = visible;
                _light.intensity = _fullLightIntensity * level;
            }

            if (!visible)
            {
                return;
            }

            float open = Mathf.Clamp01(expansion);
            _block ??= new MaterialPropertyBlock();
            _block.SetFloat(IntensityId, _fullIntensity * level * Mathf.Lerp(1f, _vacuumIntensity, open));
            _block.SetFloat(LevelId, level);
            _block.SetFloat(ExpansionId, Mathf.Lerp(_seaLevelExpansion, _vacuumExpansion, open));
            _block.SetFloat(LengthScaleId, Mathf.Lerp(1f, _vacuumLength, open));
            _block.SetFloat(VacuumId, open);
            _renderer.SetPropertyBlock(_block);
        }
    }
}
