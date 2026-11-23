using UnityEngine;

namespace Spatium.Gameplay.Sites
{
    /// <summary>
    /// The deluge's steam cloud at ignition (Sprint 6 T2): billows driven out of the flame trench's mouth and along the ground, and a
    /// boil of steam bursting up round the launch mount. Particle systems simulated in the site's own space, so the cloud stays on the
    /// ground through the floating origin's moves and drifts with the wind. Passive: where the trench runs (the pad set's geometry),
    /// how hard each part is fed (0–1) and the wind are set on it.
    /// </summary>
    public sealed class LaunchCloudView : MonoBehaviour
    {
        [SerializeField] ParticleSystem _trench;
        [SerializeField] ParticleSystem _mount;
        [Tooltip("Full emission rates, particles per second: trench, mount.")]
        [SerializeField] Vector2 _fullRates = new Vector2(30f, 14f);

        /// <summary>Fits the emitters to the pad set: the trench's mouth at the apron's +x edge, its width and depth; the mount's deck height.</summary>
        public void Place(float apronHalfSize, float trenchHalfWidth, float trenchDepth, float deckHeight)
        {
            Transform trench = _trench.transform;
            trench.localPosition = new Vector3(apronHalfSize + 2f, -trenchDepth * 0.45f, 0f);
            ParticleSystem.ShapeModule shape = _trench.shape;
            // The box emits along its +z, turned to +x (east): its x spans the trench across, its y the depth.
            shape.scale = new Vector3(trenchHalfWidth * 2f, trenchDepth * 0.8f, 2f);

            _mount.transform.localPosition = new Vector3(0f, deckHeight * 0.5f, 0f);
            ParticleSystem.ShapeModule ring = _mount.shape;
            ring.radius = Mathf.Max(6f, trenchHalfWidth * 1.4f);
        }

        /// <summary>How hard the trench and the mount are fed (0–1).</summary>
        public void SetEmission(float trench, float mount)
        {
            ParticleSystem.EmissionModule a = _trench.emission;
            a.rateOverTime = _fullRates.x * trench;
            ParticleSystem.EmissionModule b = _mount.emission;
            b.rateOverTime = _fullRates.y * mount;
        }

        /// <summary>The wind over the pad, in the site's axes (x east, z north), m/s.</summary>
        public void SetWind(Vector3 wind)
        {
            ParticleSystem.VelocityOverLifetimeModule a = _trench.velocityOverLifetime;
            a.x = wind.x;
            a.z = wind.z;
            ParticleSystem.VelocityOverLifetimeModule b = _mount.velocityOverLifetime;
            b.x = wind.x;
            b.z = wind.z;
        }

        public void Clear()
        {
            _trench.Clear();
            _mount.Clear();
        }
    }
}
