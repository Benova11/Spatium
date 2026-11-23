using UnityEngine;

namespace Spatium.Gameplay.Vehicles
{
    /// <summary>
    /// The smoke a firing vehicle leaves in the air (a world-space particle system) and its plumes' light on their surroundings (a
    /// shadowed point light). Passive — where the nozzles are and which way they fire, how much smoke, the plumes' light, and any shift of
    /// the scene origin are set on it. The smoke forms where the hot exhaust has cooled, an authored distance down the plume.
    /// </summary>
    public sealed class ExhaustTrailView : MonoBehaviour
    {
        [SerializeField] ParticleSystem _particles;
        [SerializeField] float _fullRate = 45f;
        [Tooltip("How far down the exhaust the smoke forms, m (the hot plume above it is transparent).")]
        [SerializeField] float _emissionOffset = 18f;
        [SerializeField] Light _glow;

        ParticleSystem.Particle[] _buffer;

        /// <param name="nozzleCentre">The firing nozzles' mean position (scene).</param>
        /// <param name="exhaustDirection">The way the exhaust leaves them (scene, unit).</param>
        /// <param name="strength">0 none … 1 full smoke.</param>
        public void SetEmission(Vector3 nozzleCentre, Vector3 exhaustDirection, float strength)
        {
            transform.position = nozzleCentre + exhaustDirection * _emissionOffset;
            ParticleSystem.EmissionModule emission = _particles.emission;
            emission.rateOverTime = _fullRate * strength;
        }

        /// <summary>The plumes' light: where (scene), its luminous intensity (cd; 0 off) and colour.</summary>
        public void SetGlow(Vector3 scenePosition, float candela, Color colour)
        {
            if (_glow == null)
            {
                return;
            }

            bool on = candela > 1f;
            if (_glow.enabled != on)
            {
                _glow.enabled = on;
            }

            if (on)
            {
                _glow.transform.position = scenePosition;
                _glow.intensity = candela;
                _glow.color = colour;
            }
        }

        /// <summary>Moves every live particle by <paramref name="sceneDelta"/> when the floating origin re-anchors.</summary>
        public void Shift(Vector3 sceneDelta)
        {
            int capacity = _particles.main.maxParticles;
            if (_buffer == null || _buffer.Length < capacity)
            {
                _buffer = new ParticleSystem.Particle[capacity];
            }

            int count = _particles.GetParticles(_buffer);
            for (int i = 0; i < count; i++)
            {
                _buffer[i].position += sceneDelta;
            }

            _particles.SetParticles(_buffer, count);
        }

        public void Clear()
        {
            _particles.Clear();
        }
    }
}
