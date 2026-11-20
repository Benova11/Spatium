using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace Spatium.Services.Rendering
{
    /// <summary>
    /// HDRP adapter for <see cref="ISkyRenderer"/>: drives the physically based sky's planet (centre, radius,
    /// our planet material) and the celestial lights. A passive scene object — it decides nothing.
    /// </summary>
    public sealed class HdrpSkyRenderer : MonoBehaviour, ISkyRenderer
    {
        static readonly int BodyFromSceneId = Shader.PropertyToID("_BodyFromScene");
        static readonly int StarsFromSceneId = Shader.PropertyToID("_StarsFromScene");
        static readonly int CloudOffsetId = Shader.PropertyToID("_CloudLongitudeOffset");

        [SerializeField] Volume _volume;
        [SerializeField] Light _sun;
        [SerializeField] Light _companion;

        VisualEnvironment _environment;
        PhysicallyBasedSky _sky;
        VolumetricClouds _clouds;
        HDAdditionalLightData _companionData;
        Material _material;
        Matrix4x4 _starsFromScene = Matrix4x4.identity;

        void Awake()
        {
            // Volume.profile instantiates a private copy, so the shared asset is never written at runtime.
            VolumeProfile profile = _volume.profile;
            profile.TryGet(out _environment);
            profile.TryGet(out _sky);
            profile.TryGet(out _clouds);
            _companionData = _companion.GetComponent<HDAdditionalLightData>();
        }

        void OnDestroy()
        {
            if (_material != null)
            {
                Destroy(_material);
            }
        }

        public void SetPlanet(SkyPlanetProfile profile, float radiusMetres)
        {
            if (_material != null)
            {
                Destroy(_material);
            }

            _material = new Material(profile.PlanetMaterial);
            _material.SetMatrix(StarsFromSceneId, _starsFromScene);

            _sky.renderingMode.Override(PhysicallyBasedSky.RenderingMode.Material);
            _sky.material.Override(_material);
            _sky.airDensityR.Override(profile.AirDensity * s_earthAirDensity.x);
            _sky.airDensityG.Override(profile.AirDensity * s_earthAirDensity.y);
            _sky.airDensityB.Override(profile.AirDensity * s_earthAirDensity.z);
            _sky.aerosolDensity.Override(profile.AirDensity * s_earthAerosolDensity);

            _environment.planetRadius.Override(radiusMetres);
            _environment.centerMode.Override(VisualEnvironment.PlanetMode.Manual);
            _environment.renderingSpace.Override(RenderingSpace.World);

            if (_clouds != null)
            {
                _clouds.enable.Override(profile.VolumetricClouds);
            }
        }

        public void SetPlanetPose(Vector3 centreScene, Matrix4x4 bodyFromScene)
        {
            _environment.planetCenter.Override(centreScene);
            _material.SetMatrix(BodyFromSceneId, bodyFromScene);
        }

        public void SetStars(Matrix4x4 starsFromScene)
        {
            _starsFromScene = starsFromScene;
            if (_material != null)
            {
                _material.SetMatrix(StarsFromSceneId, starsFromScene);
            }
        }

        public void SetSun(Vector3 directionToSun)
        {
            _sun.transform.rotation = Quaternion.LookRotation(-directionToSun, PerpendicularTo(directionToSun));
        }

        public void SetCompanion(Vector3 directionToBody, float angularDiameterDegrees)
        {
            _companion.transform.rotation = Quaternion.LookRotation(-directionToBody, PerpendicularTo(directionToBody));
            _companionData.angularDiameter = angularDiameterDegrees;
        }

        public void SetCloudDrift(float turns)
        {
            _material.SetFloat(CloudOffsetId, turns);
        }

        // Earth's defaults as HDRP computes them for its own sky, captured once from a default component.
        static readonly Vector3 s_earthAirDensity = DefaultAirDensity();
        static readonly float s_earthAerosolDensity = DefaultAerosolDensity();

        static Vector3 DefaultAirDensity()
        {
            var defaults = ScriptableObject.CreateInstance<PhysicallyBasedSky>();
            var density = new Vector3(defaults.airDensityR.value, defaults.airDensityG.value, defaults.airDensityB.value);
            DestroyImmediate(defaults);
            return density;
        }

        static float DefaultAerosolDensity()
        {
            var defaults = ScriptableObject.CreateInstance<PhysicallyBasedSky>();
            float density = defaults.aerosolDensity.value;
            DestroyImmediate(defaults);
            return density;
        }

        static Vector3 PerpendicularTo(Vector3 direction)
        {
            return Mathf.Abs(direction.y) < 0.99f ? Vector3.up : Vector3.forward;
        }
    }
}
