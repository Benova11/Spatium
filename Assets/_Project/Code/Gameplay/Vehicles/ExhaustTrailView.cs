using UnityEngine;

namespace Spatium.Gameplay.Vehicles
{
    /// <summary>
    /// The smoke a firing vehicle leaves in the air: a world-space particle system. Passive — where to emit, how
    /// much, and any shift of the scene origin are set on it.
    /// </summary>
    public sealed class ExhaustTrailView : MonoBehaviour
    {
        [SerializeField] ParticleSystem _particles;
        [SerializeField] float _fullRate = 45f;

        ParticleSystem.Particle[] _buffer;

        public void SetEmission(Vector3 scenePosition, float strength)
        {
            transform.position = scenePosition;
            ParticleSystem.EmissionModule emission = _particles.emission;
            emission.rateOverTime = _fullRate * strength;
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
