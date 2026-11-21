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

        /// <summary>The Sun's illuminance on a surface square to it (above any air), lux.</summary>
        void SetSunIlluminance(float lux);

        /// <summary>
        /// The radius of the planet's ground sphere, m — the datum, or under the body's lowest ground while terrain patches draw
        /// the ground near the focus (the sky's sphere then only fills what they do not cover).
        /// </summary>
        void SetPlanetRadius(float radiusMetres);

        /// <summary>
        /// Makes <paramref name="profile"/>'s body the companion drawn in the sky with its own textures (the Earth from the Moon, the
        /// Moon from the Earth), or none when <paramref name="profile"/> is null.
        /// </summary>
        void SetCompanionBody(SkyPlanetProfile profile);

        /// <summary>
        /// The companion this frame: unit direction to its centre, its apparent size, the rotation taking a scene direction to its
        /// body-fixed one, and the fraction of the Sun's illuminance it reflects onto the focus (geometric-albedo-free: (R/d)²·Φ(α)
        /// with Φ the Lambert-sphere phase law) — its light on the planet's night side and on objects.
        /// </summary>
        void SetCompanion(Vector3 directionToBody, float angularDiameterDegrees, Matrix4x4 bodyFromScene, float reflectedSunFraction);

        /// <summary>
        /// Light reflected by the sunlit ground into shadows (an airless body's only fill): a shadowless directional light
        /// travelling along <paramref name="direction"/> (scene, unit; up and toward the Sun), <paramref name="illuminance"/> lux.
        /// </summary>
        void SetGroundBounce(Vector3 direction, float illuminance);

        /// <summary>
        /// How far from the camera the Sun's shadows reach, m (a few hundred metres on the ground, far more from orbit), and the
        /// ends of the first two cascades, m, which stay on the vehicle at any range.
        /// </summary>
        void SetShadowRange(float maxDistance, float firstCascade, float secondCascade);

        /// <summary>Strength of the near-surface volumetric cloud layer, 0 (off) to 1 (full).</summary>
        void SetVolumetricCloudStrength(float strength);

        /// <summary>
        /// Anchors the planet shader's close-up ground work to the body: tiled ground detail in a surface frame, and the coast
        /// drawn around the launch site (see <see cref="GroundDetailAnchor"/>).
        /// </summary>
        void SetGroundDetail(in GroundDetailAnchor anchor);

        /// <summary>Camera exposure as EV100 (about 15 in full sunlight, low single digits on a night side).</summary>
        void SetExposure(float ev100);

        /// <summary>Longitude drift of the cloud layer in turns (0–1), so weather moves over mission time.</summary>
        void SetCloudDrift(float turns);
    }
}
