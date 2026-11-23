using UnityEngine;

namespace Spatium.Gameplay.Entry
{
    /// <summary>
    /// One vehicle's entry plasma (passive, rules §6): the shock layer hugging the windward side, the luminous wake streaming behind,
    /// ablation sparks shed downstream and the light the plasma throws on the vehicle. Its +Y points downstream (with the air past the
    /// vehicle), its origin at the stagnation point; everything is in its local space so it rides with the vehicle. A sibling of the
    /// vehicle view in the scene (like the smoke). Built by the content builder (the plasma shader on generated meshes, a particle system,
    /// a point light); all values come from <see cref="EntryEffectsPresenter"/>. Pre-exposed additive shaders: radiance in nits.
    /// </summary>
    public sealed class EntryEffectsView : MonoBehaviour
    {
        static readonly int IntensityId = Shader.PropertyToID("_Intensity");
        static readonly int ColourId = Shader.PropertyToID("_Color");
        static readonly int CoreId = Shader.PropertyToID("_CoreWhite");
        static readonly int LengthId = Shader.PropertyToID("_Length");
        static readonly int DensityId = Shader.PropertyToID("_Dense");
        static readonly int RadianceId = Shader.PropertyToID("_Radiance");

        [SerializeField] Renderer _shock;
        [SerializeField] Renderer _wake;
        [SerializeField] ParticleSystem _sparks;
        [SerializeField] Renderer _sparkRenderer;
        [SerializeField] Light _light;
        [Tooltip("The meshes are authored for a vehicle of this radius, m (the view scales them to the vehicle's).")]
        [SerializeField] float _authoredRadius = 1.25f;

        MaterialPropertyBlock _block;
        bool _visible = true;
        float _rate = -1f;

        public void SetVisible(bool visible)
        {
            if (visible == _visible)
            {
                return;
            }

            _visible = visible;
            _shock.enabled = visible;
            _wake.enabled = visible;
            _light.enabled = visible;
            if (!visible)
            {
                SetSparks(0f, 0f, Color.black, 0f);
            }
        }

        /// <summary>The stagnation point (scene), the downstream direction (scene unit) and the vehicle's radius, m.</summary>
        public void SetPose(Vector3 stagnationPoint, Vector3 downstream, float vehicleRadius)
        {
            Vector3 across = Mathf.Abs(downstream.y) < 0.95f ? Vector3.up : Vector3.right;
            transform.SetPositionAndRotation(stagnationPoint, Quaternion.LookRotation(Vector3.Cross(across, downstream), downstream));
            float scale = vehicleRadius / Mathf.Max(0.01f, _authoredRadius);
            transform.localScale = new Vector3(scale, scale, scale);
        }

        /// <summary>
        /// Where the shock layer stands (after <see cref="SetPose"/>): the centre of the face it stands off (scene) and that face's
        /// downstream axis (scene unit) — the heat shield's when it faces the flow, so the cap hugs it at the trim angle of attack.
        /// </summary>
        public void SetShockPose(Vector3 faceCentre, Vector3 axisDownstream)
        {
            Vector3 across = Mathf.Abs(axisDownstream.y) < 0.95f ? Vector3.up : Vector3.right;
            _shock.transform.SetPositionAndRotation(faceCentre, Quaternion.LookRotation(Vector3.Cross(across, axisDownstream), axisDownstream));
        }

        /// <summary>The shock layer: luminance (nits), colour (linear), how far toward white the core runs, and the air's density place (0 thin … 1 dense).</summary>
        public void SetShock(float luminance, Color colour, float coreWhite, float dense)
        {
            _block ??= new MaterialPropertyBlock();
            _block.Clear();
            _block.SetFloat(IntensityId, luminance);
            _block.SetVector(ColourId, new Vector4(colour.r, colour.g, colour.b, 1f)); // linear (SetColor would linearise it again)
            _block.SetFloat(CoreId, coreWhite);
            _block.SetFloat(DensityId, dense);
            _shock.SetPropertyBlock(_block);
        }

        /// <summary>The wake: luminance beside the vehicle (nits), colour, its length (m) and the air's density place (0 thin … 1 dense).</summary>
        public void SetWake(float luminance, Color colour, float lengthMetres, float dense)
        {
            float length = lengthMetres / Mathf.Max(1e-3f, transform.localScale.y);
            _block ??= new MaterialPropertyBlock();
            _block.Clear();
            _block.SetFloat(IntensityId, luminance);
            _block.SetVector(ColourId, new Vector4(colour.r, colour.g, colour.b, 1f)); // linear (SetColor would linearise it again)
            _block.SetFloat(LengthId, length);
            _block.SetFloat(DensityId, dense);
            _wake.SetPropertyBlock(_block);
        }

        /// <summary>Sparks per second, their speed downstream (m/s, local), their colour (0–1) and luminance (nits; the glow shader's).</summary>
        public void SetSparks(float rate, float speed, Color colour, float luminance)
        {
            if (rate != _rate)
            {
                _rate = rate;
                ParticleSystem.EmissionModule emission = _sparks.emission;
                emission.rateOverTime = rate;
            }

            if (rate <= 0f)
            {
                return;
            }

            ParticleSystem.MainModule main = _sparks.main;
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f * speed, 1.4f * speed);
            main.startColor = colour;
            _block ??= new MaterialPropertyBlock();
            _block.Clear();
            _block.SetFloat(RadianceId, luminance);
            _sparkRenderer.SetPropertyBlock(_block);
        }

        /// <summary>The plasma's light on the vehicle: colour and flux, lumens (0 off).</summary>
        public void SetLight(Color colour, float lumens)
        {
            bool on = lumens > 1f && _visible;
            if (_light.enabled != on)
            {
                _light.enabled = on;
            }

            if (on)
            {
                _light.color = colour;
                _light.intensity = lumens;
            }
        }

        /// <summary>Stops and clears everything (the view goes back to the pool).</summary>
        public void Clear()
        {
            SetVisible(false);
            _sparks.Clear();
        }
    }
}
