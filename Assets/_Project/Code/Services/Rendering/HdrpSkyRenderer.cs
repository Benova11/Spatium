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
    public sealed class HdrpSkyRenderer : MonoBehaviour, ISkyRenderer, ISkyRendererSetup, IShadowRangeReader
    {
        static readonly int BodyFromSceneId = Shader.PropertyToID("_BodyFromScene");
        static readonly int StarsFromSceneId = Shader.PropertyToID("_StarsFromScene");
        static readonly int DetailEastId = Shader.PropertyToID("_DetailEastScene");
        static readonly int DetailNorthId = Shader.PropertyToID("_DetailNorthScene");
        static readonly int DetailOffsetId = Shader.PropertyToID("_DetailOriginOffset");
        static readonly int DetailAbsoluteId = Shader.PropertyToID("_DetailOriginAbsolute");
        static readonly int DetailStrengthId = Shader.PropertyToID("_DetailStrength");
        static readonly int CoastOffsetId = Shader.PropertyToID("_CoastOffset");
        static readonly int CoastRangeId = Shader.PropertyToID("_CoastRange");
        static readonly int CloudLayerVisibilityId = Shader.PropertyToID("_CloudLayerVisibility");
        static readonly int CloudOffsetId = Shader.PropertyToID("_CloudLongitudeOffset");
        static readonly int HasCompanionId = Shader.PropertyToID("_HasCompanion");
        static readonly int CompanionDayId = Shader.PropertyToID("_CompanionDay");
        static readonly int CompanionNormalId = Shader.PropertyToID("_CompanionNormal");
        static readonly int CompanionCloudsId = Shader.PropertyToID("_CompanionClouds");
        static readonly int CompanionTintId = Shader.PropertyToID("_CompanionTint");
        static readonly int CompanionHasCloudsId = Shader.PropertyToID("_CompanionHasClouds");
        static readonly int CompanionHasNormalId = Shader.PropertyToID("_CompanionHasNormal");
        static readonly int CompanionAtmosphereId = Shader.PropertyToID("_CompanionAtmosphere");
        static readonly int CompanionLunarId = Shader.PropertyToID("_CompanionLunar");
        static readonly int CompanionDirectionId = Shader.PropertyToID("_CompanionDirection");
        static readonly int CompanionFromSceneId = Shader.PropertyToID("_CompanionFromScene");
        static readonly int CompanionIrradianceId = Shader.PropertyToID("_CompanionIrradiance");
        static readonly int CompanionLightColourId = Shader.PropertyToID("_CompanionLightColour");
        static readonly int SurfaceDayId = Shader.PropertyToID("_SurfaceDay");
        static readonly int SurfaceNormalId = Shader.PropertyToID("_SurfaceNormal");
        static readonly int HasSurfaceNormalId = Shader.PropertyToID("_HasSurfaceNormal");
        static readonly int CloudMapId = Shader.PropertyToID("_CloudMap");
        static readonly int HasCloudsId = Shader.PropertyToID("_HasClouds");
        static readonly int SurfaceTintId = Shader.PropertyToID("_SurfaceTint");
        static readonly int LunarPhotometryId = Shader.PropertyToID("_LunarPhotometry");
        static readonly int SurfaceContrastId = Shader.PropertyToID("_SurfaceContrast");
        static readonly int CompanionContrastId = Shader.PropertyToID("_CompanionContrast");
        static readonly int SurfaceScaleId = Shader.PropertyToID("_SurfaceScale");
        static readonly int CompanionScaleId = Shader.PropertyToID("_CompanionScale");
        static readonly int SunDirectionGlobalId = Shader.PropertyToID("_SpatiumSunDirection");
        static readonly int PlanetCentreGlobalId = Shader.PropertyToID("_SpatiumPlanetCentre");
        // The site's frame and coast (SiteCoast.hlsl) and the planet's ground colour (PlanetGroundAlbedo.hlsl), for the shaders outside
        // the sky that draw the same ground and sea: the near ocean and the site's ground patch.
        static readonly int SiteEastGlobalId = Shader.PropertyToID("_SpatiumSiteEast");
        static readonly int SiteNorthGlobalId = Shader.PropertyToID("_SpatiumSiteNorth");
        static readonly int SiteOriginGlobalId = Shader.PropertyToID("_SpatiumSiteOrigin");
        static readonly int DetailOffsetGlobalId = Shader.PropertyToID("_SpatiumDetailOffset");
        static readonly int BodyFromSceneGlobalId = Shader.PropertyToID("_SpatiumBodyFromScene");
        // The airless body's relief heights (ReliefMap.hlsl), for the near terrain patches to shade from the same heights as the far sphere.
        static readonly int ReliefHeightGlobalId = Shader.PropertyToID("_SpatiumReliefHeight");
        static readonly int ReliefSizeGlobalId = Shader.PropertyToID("_SpatiumReliefSize");
        static readonly int ReliefRangeGlobalId = Shader.PropertyToID("_SpatiumReliefRange");
        static readonly int GroundAerialGlobalId = Shader.PropertyToID("_SpatiumGroundAerial");
        static readonly int HasReliefGlobalId = Shader.PropertyToID("_SpatiumHasRelief");
        static readonly int SurfaceHeightId = Shader.PropertyToID("_SurfaceHeight");
        static readonly int SurfaceHeightRangeId = Shader.PropertyToID("_SurfaceHeightRange");
        static readonly int HasSurfaceHeightId = Shader.PropertyToID("_HasSurfaceHeight");
        static readonly string[] GroundTextures = { "_SurfaceDay", "_DetailNear", "_DetailFar" };
        static readonly string[] GroundColours = { "_SurfaceTint", "_DetailNearMean", "_DetailFarMean", "_DetailGroundTint", "_ShoreSand", "_SeaColor" };
        static readonly string[] GroundFloats = { "_SurfaceContrast", "_SurfaceScale", "_DetailRange", "_DetailLocalRange", "_LandGain" };

        const float MetresToKilometres = 0.001f;

        [SerializeField] Volume _volume;
        [SerializeField] Light _sun;
        [SerializeField] Light _companion;
        [SerializeField] Light _groundBounce;
        [SerializeField] StaticLightingSky _staticLightingSky;

        VolumeProfile _profile;
        VisualEnvironment _environment;
        PhysicallyBasedSky _sky;
        VolumetricClouds _clouds;
        Exposure _exposure;
        HDAdditionalLightData _companionData;
        HDAdditionalLightData _sunData;
        // The Sun's illuminance, lux: SkySettings' (its one home), pushed by the sky presenter before any reflected light uses it.
        float _sunIlluminance;
        Bloom _bloom;
        float _airBloomIntensity, _airBloomScatter, _airSunFlare;

        Material _material;
        Matrix4x4 _starsFromScene = Matrix4x4.identity;
        Vector3 _earthAirDensity;
        float _earthAerosolDensity;
        float _earthOzoneDensity;
        float _fullCloudDensity;
        bool _planetHasVolumetricClouds;
        bool _planetWantsVolumetricClouds;
        bool _volumetricCloudsAllowed = true;
        SkyPlanetProfile _companionProfile;
        float _planetRadiusKm = -1f;
        float _shadowFloor;
        float _shadowRange = -1f;
        float _firstCascade = -1f, _secondCascade = -1f;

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
            _earthOzoneDensity = _sky.ozoneDensityDimmer.value;
            _fullCloudDensity = _clouds != null ? _clouds.densityMultiplier.value : 0f;
            _companionData = _companion.GetComponent<HDAdditionalLightData>();
            _sunData = _sun.GetComponent<HDAdditionalLightData>();
            _airSunFlare = _sunData.flareMultiplier;
            if (profile.TryGet(out _bloom))
            {
                _airBloomIntensity = _bloom.intensity.value;
                _airBloomScatter = _bloom.scatter.value;
            }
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
            // The ozone layer too: left at the Earth's, it absorbs across an airless body's whole shell and darkens its ground.
            _sky.ozoneDensityDimmer.Override(profile.AirDensity * _earthOzoneDensity);

            // HDRP's VisualEnvironment takes the planet's radius and centre in kilometres.
            _planetRadiusKm = -1f;
            SetPlanetRadius(radiusMetres);
            _environment.centerMode.Override(VisualEnvironment.PlanetMode.Manual);
            _environment.renderingSpace.Override(RenderingSpace.World);

            // Without air nothing scatters sunlight round the Sun: no sky flare (HDRP's halo round the disc). The camera's bloom
            // is the sky profile's (an airless one: only the lens's own tight glare), or the volume's own (the Earth's look).
            _sunData.flareMultiplier = profile.AirDensity <= 0f ? 0f : _airSunFlare;
            if (_bloom != null)
            {
                _bloom.intensity.Override(profile.BloomIntensity >= 0f ? profile.BloomIntensity : _airBloomIntensity);
                _bloom.scatter.Override(profile.BloomScatter >= 0f ? profile.BloomScatter : _airBloomScatter);
            }

            // The site's ground takes the air's aerial perspective itself while the planet has air (GroundSurface.hlsl).
            Shader.SetGlobalFloat(GroundAerialGlobalId, profile.AirDensity > 0f ? 1f : 0f);
            _planetWantsVolumetricClouds = profile.VolumetricClouds;
            UpdateVolumetricClouds();
            ApplyCompanionLook();
            PublishGroundLook(profile.PlanetMaterial);
        }

        /// <summary>
        /// The planet's ground look as globals (the same names its sky material uses, which keeps its own values): the site's ground
        /// patch turns into this colour toward its rim (PlanetGroundAlbedo.hlsl).
        /// </summary>
        static void PublishGroundLook(Material look)
        {
            for (int i = 0; i < GroundTextures.Length; i++)
            {
                if (look.HasProperty(GroundTextures[i]) && look.GetTexture(GroundTextures[i]) != null)
                {
                    Shader.SetGlobalTexture(GroundTextures[i], look.GetTexture(GroundTextures[i]));
                }
            }

            // Colours as vectors, as the material's shader receives them: a material stores its colours sRGB and linearises them on upload.
            for (int i = 0; i < GroundColours.Length; i++)
            {
                if (look.HasProperty(GroundColours[i]))
                {
                    Color c = look.GetColor(GroundColours[i]).linear;
                    Shader.SetGlobalVector(GroundColours[i], new Vector4(c.r, c.g, c.b, c.a));
                }
            }

            for (int i = 0; i < GroundFloats.Length; i++)
            {
                if (look.HasProperty(GroundFloats[i]))
                {
                    Shader.SetGlobalFloat(GroundFloats[i], look.GetFloat(GroundFloats[i]));
                }
            }

            // The relief heights the far sphere shades from (S6 T10): the near patches take their normals from the same heights.
            Texture heights = look.HasProperty(HasSurfaceHeightId) && look.GetFloat(HasSurfaceHeightId) > 0.5f ? look.GetTexture(SurfaceHeightId) : null;
            Shader.SetGlobalFloat(HasReliefGlobalId, heights != null ? 1f : 0f);
            if (heights != null)
            {
                Shader.SetGlobalTexture(ReliefHeightGlobalId, heights);
                Shader.SetGlobalVector(ReliefSizeGlobalId, new Vector4(heights.width, heights.height, 1f / heights.width, 1f / heights.height));
                Shader.SetGlobalVector(ReliefRangeGlobalId, look.GetVector(SurfaceHeightRangeId));
            }
        }

        public void SetPlanetRadius(float radiusMetres)
        {
            float kilometres = radiusMetres * MetresToKilometres;
            if (kilometres != _planetRadiusKm)
            {
                _planetRadiusKm = kilometres;
                _environment.planetRadius.Override(kilometres);
            }
        }

        public void SetCompanionBody(SkyPlanetProfile profile)
        {
            _companionProfile = profile;
            ApplyCompanionLook();
        }

        /// <summary>Copies the companion's look (its own sky material's maps and flags) into the planet's material.</summary>
        void ApplyCompanionLook()
        {
            if (_material == null)
            {
                return;
            }

            if (_companionProfile == null || _companionProfile.PlanetMaterial == null)
            {
                _material.SetFloat(HasCompanionId, 0f);
                _companion.intensity = 0f;
                return;
            }

            Material look = _companionProfile.PlanetMaterial;
            _material.SetFloat(HasCompanionId, 1f);
            _material.SetTexture(CompanionDayId, look.GetTexture(SurfaceDayId));
            _material.SetColor(CompanionTintId, look.GetColor(SurfaceTintId));
            _material.SetFloat(CompanionContrastId, look.HasProperty(SurfaceContrastId) ? look.GetFloat(SurfaceContrastId) : 1f);
            _material.SetFloat(CompanionScaleId, look.HasProperty(SurfaceScaleId) ? look.GetFloat(SurfaceScaleId) : 1f);
            bool clouds = look.GetFloat(HasCloudsId) > 0.5f && look.GetTexture(CloudMapId) != null;
            _material.SetFloat(CompanionHasCloudsId, clouds ? 1f : 0f);
            if (clouds)
            {
                _material.SetTexture(CompanionCloudsId, look.GetTexture(CloudMapId));
            }

            bool normal = look.HasProperty(HasSurfaceNormalId) && look.GetFloat(HasSurfaceNormalId) > 0.5f;
            _material.SetFloat(CompanionHasNormalId, normal ? 1f : 0f);
            if (normal)
            {
                _material.SetTexture(CompanionNormalId, look.GetTexture(SurfaceNormalId));
            }

            _material.SetFloat(CompanionAtmosphereId, _companionProfile.AirDensity);
            _material.SetFloat(CompanionLunarId, look.HasProperty(LunarPhotometryId) ? look.GetFloat(LunarPhotometryId) : 0f);
        }

        /// <summary>The quality tier's say on volumetric clouds (<see cref="HdrpGraphicsQualityService"/>); allowed until told otherwise.</summary>
        internal void SetVolumetricCloudsAllowed(bool allowed)
        {
            _volumetricCloudsAllowed = allowed;
            UpdateVolumetricClouds();
        }

        /// <summary>Volumetric clouds draw when the planet has them and the quality tier allows them; they start hidden.</summary>
        void UpdateVolumetricClouds()
        {
            _planetHasVolumetricClouds = _planetWantsVolumetricClouds && _volumetricCloudsAllowed && _clouds != null;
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
            Shader.SetGlobalVector(PlanetCentreGlobalId, centreScene);
            _material.SetMatrix(BodyFromSceneId, bodyFromScene);
            Shader.SetGlobalMatrix(BodyFromSceneGlobalId, bodyFromScene);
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
            // Surface shaders (the regolith's photometry and its procedural crater shadows) read the Sun's direction.
            Shader.SetGlobalVector(SunDirectionGlobalId, directionToSun);
        }

        public void SetSunIlluminance(float lux)
        {
            _sunIlluminance = lux;
            if (_sun.intensity != lux)
            {
                _sun.intensity = lux;
            }
        }

        public void SetCompanion(Vector3 directionToBody, float angularDiameterDegrees, Matrix4x4 bodyFromScene, float reflectedSunFraction)
        {
            _companion.transform.rotation = Quaternion.LookRotation(-directionToBody, PerpendicularTo(directionToBody));
            _companionData.angularDiameter = angularDiameterDegrees;
            float albedo = _companionProfile != null ? _companionProfile.GeometricAlbedo : 0f;
            // Illuminance from the companion: its geometric albedo × the Sun's illuminance × (R/d)²·Φ(α) (the caller's fraction).
            float lux = albedo * _sunIlluminance * reflectedSunFraction;
            _companion.intensity = lux;
            // Earthshine is bluer than sunlight (S6 T10): the companion's light and the sky shader's night-side fill take its colour.
            Color colour = _companionProfile != null ? _companionProfile.ReflectedColour : Color.white;
            _companion.color = colour;
            _material.SetVector(CompanionLightColourId, new Vector4(colour.r, colour.g, colour.b, 1f));
            _material.SetVector(CompanionDirectionId, new Vector4(directionToBody.x, directionToBody.y, directionToBody.z,
                Mathf.Sin(0.5f * angularDiameterDegrees * Mathf.Deg2Rad)));
            _material.SetMatrix(CompanionFromSceneId, bodyFromScene);
            _material.SetFloat(CompanionIrradianceId, lux);
        }

        public void SetGroundBounce(Vector3 direction, float illuminance)
        {
            bool on = illuminance > 0.01f;
            if (_groundBounce.enabled != on)
            {
                _groundBounce.enabled = on;
            }

            if (on)
            {
                _groundBounce.transform.rotation = Quaternion.LookRotation(direction, PerpendicularTo(direction));
                _groundBounce.intensity = illuminance;
            }
        }

        /// <summary>The quality tier's shadow distance: the least the Sun's shadows reach (<see cref="HdrpGraphicsQualityService"/>).</summary>
        internal void SetShadowFloor(float distance)
        {
            _shadowFloor = distance;
            _shadowRange = -1f;
        }

        public float ShadowRange => Mathf.Max(_shadowRange, _shadowFloor);

        public void SetShadowRange(float maxDistance, float firstCascade, float secondCascade)
        {
            float range = Mathf.Max(maxDistance, _shadowFloor);
            if ((Mathf.Abs(range - _shadowRange) <= 0.02f * range && firstCascade == _firstCascade && secondCascade == _secondCascade)
                || !_profile.TryGet(out HDShadowSettings shadows))
            {
                return;
            }

            _shadowRange = range;
            _firstCascade = firstCascade;
            _secondCascade = secondCascade;
            shadows.maxShadowDistance.Override(range);
            // Four cascades: the first two always hold the vehicle (its first ~60 m and ~400 m; the cabin's few metres from the
            // cockpit), the last two the ground beyond.
            shadows.cascadeShadowSplitCount.Override(4);
            // As fractions of the range; bounded so each cascade keeps a share when the range is short (and never so small at a long
            // range that the vehicle falls into a cascade hundreds of metres wide).
            shadows.cascadeShadowSplit0.Override(Mathf.Clamp(firstCascade / range, 1e-6f, 0.05f));
            shadows.cascadeShadowSplit1.Override(Mathf.Clamp(secondCascade / range, 1e-5f, 0.15f));
            shadows.cascadeShadowSplit2.Override(Mathf.Clamp(Mathf.Sqrt(secondCascade / range), 0.15f, 0.3f));
        }

        public void SetGroundDetail(in GroundDetailAnchor anchor)
        {
            _material.SetVector(DetailEastId, anchor.EastScene);
            _material.SetVector(DetailNorthId, anchor.NorthScene);
            _material.SetVector(DetailOffsetId, anchor.OriginOffsetMetres);
            _material.SetVector(DetailAbsoluteId, anchor.OriginFromSiteMetres);
            _material.SetFloat(DetailStrengthId, anchor.Strength);
            _material.SetFloat(CoastOffsetId, anchor.CoastOffsetEastMetres);
            _material.SetFloat(CoastRangeId, Mathf.Max(anchor.CoastRangeMetres, 1f));
            Shader.SetGlobalVector(SiteEastGlobalId, anchor.EastScene);
            Shader.SetGlobalVector(SiteNorthGlobalId, anchor.NorthScene);
            Shader.SetGlobalVector(DetailOffsetGlobalId, anchor.OriginOffsetMetres);
            // No anchored site: a zero range switches the shared coast off (SiteCoast.hlsl).
            Shader.SetGlobalVector(SiteOriginGlobalId, new Vector4(anchor.OriginFromSiteMetres.x, anchor.OriginFromSiteMetres.y,
                anchor.CoastOffsetEastMetres, anchor.Strength > 0f ? Mathf.Max(anchor.CoastRangeMetres, 1f) : 0f));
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
