using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace Spatium.Services.Rendering
{
    /// <summary>
    /// HDRP adapter for <see cref="ISkyRenderer"/>: drives the physically based sky's planet (centre, radius,
    /// our planet material) and the celestial lights. A passive scene object — it decides nothing. Set up by
    /// <see cref="ISkyRendererSetup.Initialize"/> from the session's start command, not in <c>Awake</c>.
    /// </summary>
    public sealed class HdrpSkyRenderer : MonoBehaviour, ISkyRenderer, ISkyRendererSetup
    {
        static readonly int BodyFromSceneId = Shader.PropertyToID("_BodyFromScene");
        static readonly int StarsFromSceneId = Shader.PropertyToID("_StarsFromScene");
        static readonly int DetailEastId = Shader.PropertyToID("_DetailEastScene");
        static readonly int DetailNorthId = Shader.PropertyToID("_DetailNorthScene");
        static readonly int DetailOffsetId = Shader.PropertyToID("_DetailOriginOffset");
        static readonly int DetailAbsoluteId = Shader.PropertyToID("_DetailOriginAbsolute");
        static readonly int DetailStrengthId = Shader.PropertyToID("_DetailStrength");
        static readonly int CloudLayerVisibilityId = Shader.PropertyToID("_CloudLayerVisibility");
        static readonly int CloudOffsetId = Shader.PropertyToID("_CloudLongitudeOffset");

        const float MetresToKilometres = 0.001f;

        [SerializeField] Volume _volume;
        [SerializeField] Light _sun;
        [SerializeField] Light _companion;
        [SerializeField] StaticLightingSky _staticLightingSky;

        VolumeProfile _profile;
        VisualEnvironment _environment;
        PhysicallyBasedSky _sky;
        VolumetricClouds _clouds;
        Exposure _exposure;
        HDAdditionalLightData _companionData;
        Material _material;
        Matrix4x4 _starsFromScene = Matrix4x4.identity;
        Vector3 _earthAirDensity;
        float _earthAerosolDensity;
        float _fullCloudDensity;
        bool _planetHasVolumetricClouds;

        public void Initialize()
        {
            if (_profile != null)
            {
                return;
            }

            // Volume.profile instantiates a private copy, so the shared asset is never written at runtime.
            VolumeProfile profile = _volume.profile;
            _profile = profile;
            profile.TryGet(out _environment);
            profile.TryGet(out _sky);
            profile.TryGet(out _clouds);
            profile.TryGet(out _exposure);

            // HDRP attenuates directional lights by the atmosphere of the *static lighting sky's* planet, not the
            // camera volume's. Point it at the live profile, or sunlight on objects is computed for a default
            // planet at the world origin.
            _staticLightingSky.profile = profile;
            _staticLightingSky.staticLightingSkyUniqueID = (int)SkyType.PhysicallyBased;

            // Earth's air as HDRP computes it for its own sky: the component's defaults, read before any override.
            _earthAirDensity = new Vector3(_sky.airDensityR.value, _sky.airDensityG.value, _sky.airDensityB.value);
            _earthAerosolDensity = _sky.aerosolDensity.value;
            _fullCloudDensity = _clouds != null ? _clouds.densityMultiplier.value : 0f;
            _companionData = _companion.GetComponent<HDAdditionalLightData>();
        }

        /// <summary>
        /// Leaves nothing behind when the scene goes (revert to launch reloads it): the planet material and the volume's
        /// private profile copy, components included — HDRP's <c>Volume</c> does not destroy the copy it made.
        /// </summary>
        void OnDestroy()
        {
            if (_material != null)
            {
                Destroy(_material);
            }

            if (_profile != null)
            {
                if (_staticLightingSky != null && _staticLightingSky.profile == _profile)
                {
                    _staticLightingSky.profile = null;
                }

                for (int i = 0; i < _profile.components.Count; i++)
                {
                    Destroy(_profile.components[i]);
                }

                Destroy(_profile);
                _profile = null;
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
            _sky.airDensityR.Override(profile.AirDensity * _earthAirDensity.x);
            _sky.airDensityG.Override(profile.AirDensity * _earthAirDensity.y);
            _sky.airDensityB.Override(profile.AirDensity * _earthAirDensity.z);
            _sky.aerosolDensity.Override(profile.AirDensity * _earthAerosolDensity);

            // HDRP's VisualEnvironment takes the planet's radius and centre in kilometres.
            _environment.planetRadius.Override(radiusMetres * MetresToKilometres);
            _environment.centerMode.Override(VisualEnvironment.PlanetMode.Manual);
            _environment.renderingSpace.Override(RenderingSpace.World);

            _planetHasVolumetricClouds = profile.VolumetricClouds && _clouds != null;
            if (_clouds != null)
            {
                _clouds.enable.Override(false);
            }
        }

        public void SetVolumetricCloudStrength(float strength)
        {
            // The planet shader's painted cloud layer is the far view of the same weather: it fades in as the
            // volumetric layer fades out, so the two are never drawn on top of each other.
            _material.SetFloat(CloudLayerVisibilityId, _planetHasVolumetricClouds ? 1f - strength : 1f);

            if (!_planetHasVolumetricClouds)
            {
                return;
            }

            bool visible = strength > 0.001f;
            if (_clouds.enable.value != visible)
            {
                _clouds.enable.Override(visible);
            }

            if (visible)
            {
                _clouds.densityMultiplier.Override(_fullCloudDensity * strength);
            }
        }

        public void SetPlanetPose(Vector3 centreScene, Matrix4x4 bodyFromScene)
        {
            _environment.planetCenter.Override(centreScene * MetresToKilometres);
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

        public void SetGroundDetail(Vector3 eastScene, Vector3 northScene, Vector2 originOffsetMetres, Vector2 originFromSiteMetres, float strength)
        {
            _material.SetVector(DetailEastId, eastScene);
            _material.SetVector(DetailNorthId, northScene);
            _material.SetVector(DetailOffsetId, originOffsetMetres);
            _material.SetVector(DetailAbsoluteId, originFromSiteMetres);
            _material.SetFloat(DetailStrengthId, strength);
        }

        public void SetExposure(float ev100)
        {
            _exposure.mode.Override(ExposureMode.Fixed);
            _exposure.fixedExposure.Override(ev100);
        }

        public void SetCloudDrift(float turns)
        {
            _material.SetFloat(CloudOffsetId, turns);
        }

        static Vector3 PerpendicularTo(Vector3 direction)
        {
            return Mathf.Abs(direction.y) < 0.99f ? Vector3.up : Vector3.forward;
        }
    }
}
