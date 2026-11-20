using UnityEngine;

namespace Spatium.Gameplay.Vehicles
{
    /// <summary>
    /// Regolith blown off the ground by a firing engine close above it, in vacuum (Sprint 4 T7): a world-space particle system
    /// on the ground under the nozzles throwing thin sheets of grains radially outward at a few degrees above the surface —
    /// ballistic, no drag, no billowing; emission stops the moment the engine does and the grains already in flight leave the
    /// view within a second. Passive: where on the ground, which way is up there, and how strongly (0–1) are set on it.
    /// </summary>
    public sealed class SurfaceDustView : MonoBehaviour
    {
        [SerializeField] ParticleSystem _particles;
        [SerializeField] float _fullRate = 900f;

        public void SetEmission(Vector3 groundPoint, Vector3 groundUp, float strength)
        {
            transform.SetPositionAndRotation(groundPoint, Quaternion.FromToRotation(Vector3.up, groundUp));
            ParticleSystem.EmissionModule emission = _particles.emission;
            emission.rateOverTime = _fullRate * strength;
        }

        public void Clear()
        {
            ParticleSystem.EmissionModule emission = _particles.emission;
            emission.rateOverTime = 0f;
            _particles.Clear();
        }
    }
}
