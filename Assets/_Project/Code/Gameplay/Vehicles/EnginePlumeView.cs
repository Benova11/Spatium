using UnityEngine;

namespace Spatium.Gameplay.Vehicles
{
    /// <summary>One engine's exhaust plume. Passive: a level (0–1) is set on it.</summary>
    public sealed class EnginePlumeView : MonoBehaviour
    {
        static readonly int IntensityId = Shader.PropertyToID("_Intensity");
        static readonly int LevelId = Shader.PropertyToID("_Level");

        [SerializeField] Renderer _renderer;
        [SerializeField] Light _light;
        [SerializeField] float _fullIntensity = 1f;
        [SerializeField] float _fullLightIntensity;

        MaterialPropertyBlock _block;

        public void SetLevel(float level)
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

            _block ??= new MaterialPropertyBlock();
            _block.SetFloat(IntensityId, _fullIntensity * level);
            _block.SetFloat(LevelId, level);
            _renderer.SetPropertyBlock(_block);
        }
    }
}
