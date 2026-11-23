using UnityEngine;

namespace Spatium.Gameplay.Sites
{
    /// <summary>
    /// The site's night lamps (S6 T10): the small point lamps (Spatium/FX/Lamp: red obstruction lights on the towers and masts, sodium road
    /// lamps, a facility's lit doors and windows; their intensities are authored data in the mesh) and the lights that pool on the ground
    /// round the flood masts. Passive: a level (0 off … 1 full, with the floodlights) is set on it.
    /// </summary>
    public sealed class SiteLampsView : MonoBehaviour
    {
        static readonly int LevelId = Shader.PropertyToID("_Level");

        [SerializeField] Renderer _lamps;
        [SerializeField] Light[] _pools = new Light[0];
        [Tooltip("Each pool light's luminous intensity at full level, candela.")]
        [SerializeField] float[] _poolIntensity = new float[0];

        MaterialPropertyBlock _block;
        float _level = -1f;

        public void SetLevel(float level)
        {
            if (Mathf.Abs(level - _level) < 1e-3f)
            {
                return;
            }

            _level = level;
            bool on = level > 0.001f;
            if (_lamps.enabled != on)
            {
                _lamps.enabled = on;
            }

            _block ??= new MaterialPropertyBlock();
            _block.SetFloat(LevelId, level);
            _lamps.SetPropertyBlock(_block);
            for (int i = 0; i < _pools.Length; i++)
            {
                if (_pools[i].enabled != on)
                {
                    _pools[i].enabled = on;
                }

                _pools[i].intensity = _poolIntensity[i] * level;
            }
        }
    }
}
