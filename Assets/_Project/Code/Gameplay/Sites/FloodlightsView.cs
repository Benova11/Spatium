using UnityEngine;

namespace Spatium.Gameplay.Sites
{
    /// <summary>
    /// A facility piece's floodlights (Sprint 6 T2): spot lights at the art's <c>light_flood_*</c> markers, the shafts their beams make
    /// in the humid air (Spatium/FX/Beam) and the glowing lamp heads. Passive: a level (0 off … 1 full) is set on it; the full
    /// intensities are authored data (the art import writes them).
    /// </summary>
    public sealed class FloodlightsView : MonoBehaviour
    {
        static readonly int CandelaId = Shader.PropertyToID("_Candela");

        [SerializeField] Light[] _lights = new Light[0];
        [Tooltip("Each light's luminous intensity at full level, candela.")]
        [SerializeField] float[] _fullIntensity = new float[0];
        [SerializeField] Renderer[] _beams = new Renderer[0];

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
            for (int i = 0; i < _lights.Length; i++)
            {
                if (_lights[i].enabled != on)
                {
                    _lights[i].enabled = on;
                }

                _lights[i].intensity = _fullIntensity[i] * level;
            }

            _block ??= new MaterialPropertyBlock();
            for (int i = 0; i < _beams.Length; i++)
            {
                if (_beams[i].enabled != on)
                {
                    _beams[i].enabled = on;
                }

                // Each shaft carries its own lamp's light (the beams are the lights' children, in the same order).
                _block.SetFloat(CandelaId, _fullIntensity[i] * level);
                _beams[i].SetPropertyBlock(_block);
            }
        }
    }
}
