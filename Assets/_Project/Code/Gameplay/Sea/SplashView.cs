using UnityEngine;

namespace Spatium.Gameplay.Sea
{
    /// <summary>
    /// A vehicle's splash on water (passive, rules §6; T7, rebuilt T10): a white crown of water thrown up and out from the hull's rim,
    /// jets squeezed straight up beside it, the white water churned at its foot, a mist that drifts and falls, and foam flecks thrown
    /// on the surface — world-space particle systems in the spray shader (lit by the Sun and the sky like the scene, never glowing; the
    /// lasting foam ring on the water is the ocean shader's). Where, which way is up, how big (1 = the reference splash) and how sunlit
    /// come from <see cref="SplashPresenter"/>; origin re-anchors move what is in flight.
    /// </summary>
    public sealed class SplashView : MonoBehaviour
    {
        static readonly int RadianceId = Shader.PropertyToID("_Radiance");

        [SerializeField] ParticleSystem _crown;
        [SerializeField] ParticleSystem _column;
        [SerializeField] ParticleSystem _skirt;
        [SerializeField] ParticleSystem _spray;
        [SerializeField] ParticleSystem _foam;
        [SerializeField] Renderer[] _renderers = System.Array.Empty<Renderer>();
        [Tooltip("Crown droplets, jet droplets, white-water puffs, mist puffs and foam flecks in the reference splash.")]
        [SerializeField] int _crownCount = 1800;
        [SerializeField] int _columnCount = 500;
        [SerializeField] int _skirtCount = 60;
        [SerializeField] int _sprayCount = 120;
        [SerializeField] int _foamCount = 160;
        [Tooltip("The crown's and the jets' launch speeds in the reference splash, m/s.")]
        [SerializeField] float _crownSpeed = 9f;
        [SerializeField] float _columnSpeed = 13f;

        ParticleSystem.Particle[] _buffer;
        MaterialPropertyBlock _block;
        float _radiance = -1f;

        /// <summary>Plays a splash at <paramref name="point"/> (scene, on the water) with the water's <paramref name="up"/>.</summary>
        public void Play(Vector3 point, Vector3 up, float size, float foamLife)
        {
            transform.SetPositionAndRotation(point, Quaternion.FromToRotation(Vector3.up, up));
            float s = Mathf.Max(0.05f, size);
            float speed = Mathf.Sqrt(s);
            ParticleSystem.MainModule crown = _crown.main;
            // A wide spread of launch speeds: the crown's rim is ragged, not a flat-topped wall.
            crown.startSpeed = new ParticleSystem.MinMaxCurve(0.25f * _crownSpeed * speed, _crownSpeed * speed);
            ParticleSystem.MainModule column = _column.main;
            column.startSpeed = new ParticleSystem.MinMaxCurve(0.4f * _columnSpeed * speed, _columnSpeed * speed);
            ParticleSystem.MainModule foam = _foam.main;
            foam.startLifetime = new ParticleSystem.MinMaxCurve(0.6f * foamLife, foamLife);
            _crown.Emit(Mathf.RoundToInt(_crownCount * s));
            _column.Emit(Mathf.RoundToInt(_columnCount * s));
            _skirt.Emit(Mathf.RoundToInt(_skirtCount * s));
            _spray.Emit(Mathf.RoundToInt(_sprayCount * s));
            _foam.Emit(Mathf.RoundToInt(_foamCount * Mathf.Sqrt(s)));
        }

        /// <summary>A white sheet's radiance in the sea's sunlight, nits (albedo × sunlight / π: dark at night).</summary>
        public void SetRadiance(float nits)
        {
            if (nits == _radiance)
            {
                return;
            }

            _radiance = nits;
            _block ??= new MaterialPropertyBlock();
            _block.Clear();
            _block.SetFloat(RadianceId, nits);
            for (int i = 0; i < _renderers.Length; i++)
            {
                _renderers[i].SetPropertyBlock(_block);
            }
        }

        /// <summary>Moves everything in flight or afloat by <paramref name="sceneDelta"/> when the floating origin re-anchors.</summary>
        public void Shift(Vector3 sceneDelta)
        {
            Shift(_crown, sceneDelta);
            Shift(_column, sceneDelta);
            Shift(_skirt, sceneDelta);
            Shift(_spray, sceneDelta);
            Shift(_foam, sceneDelta);
        }

        public void Clear()
        {
            _crown.Clear();
            _column.Clear();
            _skirt.Clear();
            _spray.Clear();
            _foam.Clear();
        }

        void Shift(ParticleSystem particles, Vector3 delta)
        {
            if (particles.particleCount == 0)
            {
                return;
            }

            int capacity = particles.main.maxParticles;
            if (_buffer == null || _buffer.Length < capacity)
            {
                _buffer = new ParticleSystem.Particle[capacity];
            }

            int count = particles.GetParticles(_buffer);
            for (int i = 0; i < count; i++)
            {
                _buffer[i].position += delta;
            }

            particles.SetParticles(_buffer, count);
        }
    }
}
