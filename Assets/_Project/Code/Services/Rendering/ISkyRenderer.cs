using UnityEngine;

namespace Spatium.Services.Rendering
{
    /// <summary>
    /// The sky, the planet it shows and the celestial lights, wrapped (rules §10, ADR-0021): nothing outside
    /// this adapter touches an HDRP <c>Volume</c>, sky material or light. All inputs are scene-space values
    /// already relative to the floating origin.
    /// </summary>
    public interface ISkyRenderer
    {
        /// <summary>Makes <paramref name="profile"/> the sky's planet, with the given radius in metres.</summary>
        void SetPlanet(SkyPlanetProfile profile, float radiusMetres);

        /// <summary>Where the planet's centre is in the scene, and the rotation taking a scene direction to a body-fixed one.</summary>
        void SetPlanetPose(Vector3 centreScene, Matrix4x4 bodyFromScene);

        /// <summary>The rotation taking a scene direction to a star-map direction.</summary>
        void SetStars(Matrix4x4 starsFromScene);

        /// <summary>Unit direction from the focus to the Sun, in the scene.</summary>
        void SetSun(Vector3 directionToSun);

        /// <summary>The other visible body (the Moon from Earth, Earth from the Moon): direction and apparent size.</summary>
        void SetCompanion(Vector3 directionToBody, float angularDiameterDegrees);

        /// <summary>Strength of the near-surface volumetric cloud layer, 0 (off) to 1 (full).</summary>
        void SetVolumetricCloudStrength(float strength);

        /// <summary>
        /// Anchors tiled ground detail to the body: a surface frame's east and north in the scene, the scene
        /// origin's offset in that frame in metres — wrapped to the detail tile for precision, and unwrapped (metres
        /// east/north of the site) for features placed around it such as the coast — and a strength (0 = none).
        /// </summary>
        void SetGroundDetail(Vector3 eastScene, Vector3 northScene, Vector2 originOffsetMetres, Vector2 originFromSiteMetres, float strength);

        /// <summary>Camera exposure as EV100 (about 15 in full sunlight, low single digits on a night side).</summary>
        void SetExposure(float ev100);

        /// <summary>Longitude drift of the cloud layer in turns (0–1), so weather moves over mission time.</summary>
        void SetCloudDrift(float turns);
    }
}
