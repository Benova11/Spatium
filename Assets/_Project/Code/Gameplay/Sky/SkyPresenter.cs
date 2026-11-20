using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Gameplay.Bodies;
using Spatium.Gameplay.Session;
using Spatium.Gameplay.Sites;
using Spatium.Gameplay.Space;
using Spatium.Services.Rendering;
using UnityEngine;

namespace Spatium.Gameplay.Sky
{
    /// <summary>
    /// Keeps the sky in step with the floating origin: the origin's body is the sky's planet; the Sun and the
    /// companion body (the planet's largest child, or its parent when it has none) are placed from the ephemeris.
    /// </summary>
    public sealed class SkyPresenter : IFramePresenter
    {
        // Rotation taking J2000 ecliptic axes to J2000 equatorial axes (the star map's): about +X by the obliquity.
        const double ObliquityRadians = 23.4392911 * MathD.DegreesToRadians;
        const double SecondsPerCloudTurn = 14.0 * 86400.0;
        const double CloudFadeStart = 18000.0;
        const double CloudFadeEnd = 45000.0;
        const double DetailWrapMetres = 1024.0;
        const double SunlitExposure = 14.6;
        const double ShadowExposure = 5.5;
        const double TwilightDepth = 60000.0;
        const double ExposureAdaptationSeconds = 1.5;

        readonly ISkyRenderer _sky;
        readonly IFloatingOrigin _origin;
        readonly IBodyCatalog _bodies;
        readonly IBodyFrames _frames;
        readonly IBodyPresentationCatalog _presentation;
        readonly ILaunchSiteFrame _site;
        readonly Matrix4x4 _starsFromScene;

        BodyId _planet = BodyId.None;
        BodyId _companion = BodyId.None;
        double _exposure = -1;

        public SkyPresenter(
            ISkyRenderer sky,
            IFloatingOrigin origin,
            IBodyCatalog bodies,
            IBodyFrames frames,
            IBodyPresentationCatalog presentation,
            ILaunchSiteFrame site)
        {
            _sky = sky;
            _origin = origin;
            _bodies = bodies;
            _frames = frames;
            _presentation = presentation;
            _site = site;

            // Takes ecliptic axes to equatorial ones: Earth's pole (0, sin ε, cos ε) must land on the star map's +Z (north).
            QuaternionD equatorialFromEcliptic = QuaternionD.AxisAngle(Vector3d.UnitX, ObliquityRadians);
            _starsFromScene = Matrix4x4.Rotate(SceneSpace.ToScene(equatorialFromEcliptic));
        }

        public void Present(float frameSeconds)
        {
            BodyId planet = _origin.Body;
            if (planet != _planet)
            {
                ChangePlanet(planet);
            }

            double time = _origin.Time;
            Vector3 centre = _origin.ToScene(planet, Vector3d.Zero);
            Quaternion sceneFromBody = SceneSpace.ToScene(_frames.BodyFixedToInertial(planet, time));
            _sky.SetPlanetPose(centre, Matrix4x4.Rotate(Quaternion.Inverse(sceneFromBody)));
            // Volumetric clouds are a near-surface effect: full below 18 km, gone by 45 km, where the planet
            // shader's own cloud layer carries the view.
            double altitude = _origin.Position.Magnitude - _bodies.Get(planet).Radius;
            _sky.SetVolumetricCloudStrength((float)MathD.Clamp01((CloudFadeEnd - altitude) / (CloudFadeEnd - CloudFadeStart)));
            _sky.SetCloudDrift((float)((time / SecondsPerCloudTurn) % 1.0));

            UpdateGroundDetail(planet, time);

            Vector3d toSun = _origin.OffsetTo(_bodies.Root, Vector3d.Zero).Normalized;
            _sky.SetSun(SceneSpace.ToScene(toSun));
            UpdateExposure(planet, toSun, frameSeconds);

            if (!_companion.IsNone)
            {
                Vector3d toCompanion = _origin.OffsetTo(_companion, Vector3d.Zero);
                double distance = toCompanion.Magnitude;
                double angularDiameter = 2.0 * System.Math.Asin(MathD.Clamp(_bodies.Get(_companion).Radius / distance, 0.0, 1.0));
                _sky.SetCompanion(SceneSpace.ToScene(toCompanion / distance), (float)(angularDiameter * MathD.RadiansToDegrees));
            }
        }

        /// <summary>Anchors the planet shader's tiled ground detail to the launch site's surface frame.</summary>
        void UpdateGroundDetail(BodyId planet, double time)
        {
            if (planet != _site.Body)
            {
                _sky.SetGroundDetail(Vector3.right, Vector3.forward, Vector2.zero, 0f);
                return;
            }

            SurfaceSiteFrame frame = _site.FrameAt(time);
            Vector3d fromSite = _origin.Position - frame.Position;
            double east = Vector3d.Dot(fromSite, frame.East) % DetailWrapMetres;
            double north = Vector3d.Dot(fromSite, frame.North) % DetailWrapMetres;
            _sky.SetGroundDetail(SceneSpace.ToScene(frame.East), SceneSpace.ToScene(frame.North), new Vector2((float)east, (float)north), 1f);
        }

        /// <summary>
        /// The camera operator: exposes for sunlight when the focus is lit and opens up in the planet's shadow.
        /// The lit fraction falls off over the last kilometres before the sun-ray grazes the surface (twilight).
        /// </summary>
        void UpdateExposure(BodyId planet, Vector3d toSun, float frameSeconds)
        {
            Vector3d position = _origin.Position;
            double radius = _bodies.Get(planet).Radius;
            double along = Vector3d.Dot(position, toSun);
            // The light source never shadows itself: only a planet between the focus and the Sun does.
            double clearance = along >= 0 || planet == _bodies.Root ? double.MaxValue : (position - toSun * along).Magnitude - radius;
            double lit = MathD.Clamp01((clearance + TwilightDepth) / (2.0 * TwilightDepth));
            double target = MathD.Lerp(ShadowExposure, SunlitExposure, lit);
            double blend = 1.0 - System.Math.Exp(-frameSeconds / ExposureAdaptationSeconds);
            _exposure = _exposure < 0 ? target : MathD.Lerp(_exposure, target, blend);
            _sky.SetExposure((float)_exposure);
        }

        void ChangePlanet(BodyId planet)
        {
            _planet = planet;
            CelestialBodyDefinition definition = _bodies.Get(planet);
            _sky.SetPlanet(_presentation.Get(planet).SkyProfile, (float)definition.Radius);
            _sky.SetStars(_starsFromScene);
            _companion = CompanionOf(definition);
        }

        BodyId CompanionOf(CelestialBodyDefinition planet)
        {
            var children = _bodies.ChildrenOf(planet.Id);
            if (children.Count > 0)
            {
                return children[0];
            }

            // A moon looks back at its planet; a planet without moons has no companion (the Sun is its own light).
            return planet.Parent == _bodies.Root ? BodyId.None : planet.Parent;
        }
    }
}
