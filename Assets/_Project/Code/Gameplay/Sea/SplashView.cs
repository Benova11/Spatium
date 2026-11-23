using UnityEngine;

namespace Spatium.Gameplay.Sea
{
    /// <summary>
    /// A vehicle's splash on water (passive, rules §6): a burst of droplets thrown up in a column and a sheet round the hull, a mist of
    /// spray drifting off, and a ring of foam that spreads and fades on the water — world-space particle systems (each a stretched or
    /// flat sheet in the glow shader, its radiance the sunlight it scatters). Where, which way is up, how big (1 = the reference splash)
    /// and how sunlit come from <see cref="SplashPresenter"/>; origin re-anchors move what is in flight.
    /// </summary>
    public sealed class SplashView : MonoBehaviour
    {
        static readonly int RadianceId = Shader.PropertyToID("_Radiance");

        [SerializeField] ParticleSystem _column;
        [SerializeField] ParticleSystem _spray;
        [SerializeField] ParticleSystem _foam;
        [SerializeField] Renderer[] _renderers = System.Array.Empty<Renderer>();
        [Tooltip("Droplets, mist puffs and foam patches in the reference splash.")]
        [SerializeField] int _columnCount = 900;
        [SerializeField] int _sprayCount = 140;
        [SerializeField] int _foamCount = 220;
        [Tooltip("The column's launch speed in the reference splash, m/s.")]
        [SerializeField] float _columnSpeed = 11f;

        ParticleSystem.Particle[] _buffer;
        MaterialPropertyBlock _block;
        float _radiance = -1f;

        /// <summary>Plays a splash at <paramref name="point"/> (scene, on the water) with the water's <paramref name="up"/>.</summary>
        public void Play(Vector3 point, Vector3 up, float size, float foamLife)
        {
            transform.SetPositionAndRotation(point, Quaternion.FromToRotation(Vector3.up, up));
            float s = Mathf.Max(0.05f, size);
            ParticleSystem.MainModule column = _column.main;
            column.startSpeed = new ParticleSystem.MinMaxCurve(0.35f * _columnSpeed * Mathf.Sqrt(s), _columnSpeed * Mathf.Sqrt(s));
            ParticleSystem.MainModule foam = _foam.main;
            foam.startLifetime = new ParticleSystem.MinMaxCurve(0.6f * foamLife, foamLife);
            _column.Emit(Mathf.RoundToInt(_columnCount * s));
            _spray.Emit(Mathf.RoundToInt(_sprayCount * s));
            _foam.Emit(Mathf.RoundToInt(_foamCount * Mathf.Sqrt(s)));
        }

        /// <summary>The sunlit radiance of foam and spray, nits (albedo × sunlight / π: dark at night).</summary>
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
            Shift(_column, sceneDelta);
            Shift(_spray, sceneDelta);
            Shift(_foam, sceneDelta);
        }

        public void Clear()
        {
            _column.Clear();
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
