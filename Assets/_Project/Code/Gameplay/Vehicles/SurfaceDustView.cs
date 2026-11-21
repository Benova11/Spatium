using UnityEngine;

namespace Spatium.Gameplay.Vehicles
{
    /// <summary>
    /// Regolith blown off the ground by a firing engine close above it, in vacuum (Sprint 4 T7): a world-space particle system
    /// on the ground under the nozzles throwing thin sheets of grains radially outward at a few degrees above the surface —
    /// ballistic under the body's gravity along the ground's down, no drag, no billowing; emission stops the moment the engine
    /// does. Passive: where on the ground, which way is up there, the body's gravity, the sunlight on the grains and how strongly
    /// (0–1) are set on it; origin re-anchors move the grains in flight with the ground.
    /// </summary>
    public sealed class SurfaceDustView : MonoBehaviour
    {
        [SerializeField] ParticleSystem _particles;
        [SerializeField] float _fullRate;
        [Tooltip("The sheets' colour in full sunlight, sRGB-encoded as particle colours are (linear nits = value^2.2).")]
        [SerializeField] Color _sunlit = Color.white;

        ParticleSystem.Particle[] _buffer;
        float _rate = -1f;

        /// <summary>Places the source on the ground and sets its rate (0–1 of full), the grains' fall and how sunlit they are (0–1).</summary>
        public void SetEmission(Vector3 groundPoint, Vector3 groundUp, float strength, float gravity, float sunlight)
        {
            transform.SetPositionAndRotation(groundPoint, Quaternion.FromToRotation(Vector3.up, groundUp));
            float rate = _fullRate * strength;
            if (rate != _rate)
            {
                _rate = rate;
                ParticleSystem.EmissionModule emission = _particles.emission;
                emission.rateOverTime = rate;
            }

            if (rate <= 0f)
            {
                return;
            }

            ParticleSystem.ForceOverLifetimeModule fall = _particles.forceOverLifetime;
            fall.y = new ParticleSystem.MinMaxCurve(-gravity);
            ParticleSystem.MainModule main = _particles.main;
            // Particle colours are sRGB-encoded (linearised by the renderer): scale by the sunlight's encoded value.
            Color colour = _sunlit;
            float encoded = Mathf.Pow(Mathf.Max(0f, sunlight), 1f / 2.2f);
            main.startColor = new Color(colour.r * encoded, colour.g * encoded, colour.b * encoded, colour.a);
        }

        /// <summary>Moves every grain in flight by <paramref name="sceneDelta"/> when the floating origin re-anchors.</summary>
        public void Shift(Vector3 sceneDelta)
        {
            if (_particles.particleCount == 0)
            {
                return;
            }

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

        /// <summary>Stops emitting and removes the grains in flight.</summary>
        public void Clear()
        {
            _rate = 0f;
            ParticleSystem.EmissionModule emission = _particles.emission;
            emission.rateOverTime = 0f;
            _particles.Clear();
        }
    }
}
