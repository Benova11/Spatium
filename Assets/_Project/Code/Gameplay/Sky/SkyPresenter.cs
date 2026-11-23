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
    /// Keeps the sky in step with the floating origin: the planet and companion the selection rule names
    /// (<see cref="ISkyBodySelection"/>: the origin's body is the planet), the planet's pose and ground-sphere radius, the
    /// companion's place, size, rotation and the light it reflects, the Sun from the ephemeris and how far the Sun's shadows reach.
    /// The exposure is the camera operator's (<see cref="ExposureOperator"/>, after this).
    /// </summary>
    public sealed class SkyPresenter : IFramePresenter, ISkyPlanet
    {
        // Rotation taking J2000 ecliptic axes to J2000 equatorial axes (the star map's): about +X by the obliquity.
        const double ObliquityRadians = 23.4392911 * MathD.DegreesToRadians;

        readonly ISkyRenderer _sky;
        readonly IFloatingOrigin _origin;
        readonly IBodyCatalog _bodies;
        readonly IBodyFrames _frames;
        readonly IEphemeris _ephemeris;
        readonly IBodyPresentationCatalog _presentation;
        readonly ILaunchSiteFrame _site;
        readonly SkySettings _settings;
        readonly ISkyBodySelection _selection;
        readonly Matrix4x4 _starsFromScene;

        BodyId _planet = BodyId.None;
        BodyId _companion = BodyId.None;

        public SkyPresenter(
            ISkyRenderer sky,
            IFloatingOrigin origin,
            ISolarSystem solarSystem,
            IBodyPresentationCatalog presentation,
            ILaunchSiteFrame site,
            SkySettings settings,
            ISkyBodySelection selection)
        {
            _sky = sky;
            _origin = origin;
            _bodies = solarSystem.Bodies;
            _frames = solarSystem.Frames;
            _ephemeris = solarSystem.Ephemeris;
            _presentation = presentation;
            _site = site;
            _settings = settings;
            _selection = selection;

            // Takes ecliptic axes to equatorial ones: Earth's pole (0, sin ε, cos ε) must land on the star map's +Z (north).
            QuaternionD equatorialFromEcliptic = QuaternionD.AxisAngle(Vector3d.UnitX, ObliquityRadians);
            _starsFromScene = Matrix4x4.Rotate(SceneSpace.ToScene(equatorialFromEcliptic));
        }

        public BodyId Planet => _planet;

        public bool Airless { get; private set; }

        public bool Changed { get; private set; }

        public void Present(float frameSeconds)
        {
            Changed = false;
            double time = _origin.Time;
            double altitude = _origin.Position.Magnitude - _bodies.Get(_origin.Body).Radius;
            SkyBodies bodies = _selection.Select(_origin.Body, altitude);
            BodyId planet = bodies.Planet;
            if (planet != _planet || bodies.Companion != _companion)
            {
                ChangeBodies(bodies);
            }

            _sky.SetPlanetRadius((float)bodies.PlanetRadius);
            Vector3 centre = _origin.ToScene(planet, Vector3d.Zero);
            _sky.SetPlanetPose(centre, BodyFromScene(planet, time));
            // Volumetric clouds are a near-surface effect: full below the fade start, gone by its end, where the planet
            // shader's own cloud layer carries the view.
            _sky.SetVolumetricCloudStrength((float)MathD.Clamp01((_settings.CloudFadeEnd - altitude) / (_settings.CloudFadeEnd - _settings.CloudFadeStart)));
            _sky.SetCloudDrift((float)((time / _settings.CloudDriftPeriod) % 1.0));

            UpdateGroundDetail(planet, time);

            Vector3d toSun = _origin.OffsetTo(_bodies.Root, Vector3d.Zero).Normalized;
            // The Sun's illuminance (SkySettings, its one home) is set once at session start (InitializeSkyCommand).
            _sky.SetSun(SceneSpace.ToScene(toSun));
            _sky.SetShadowRange((float)System.Math.Min(_settings.MaxShadowRange, System.Math.Max(0.0, altitude) * _settings.ShadowRangePerAltitude),
                (float)_settings.FirstShadowCascade, (float)_settings.SecondShadowCascade);

            if (!_companion.IsNone)
            {
                UpdateCompanion(time);
            }
        }

        Matrix4x4 BodyFromScene(BodyId body, double time) =>
            Matrix4x4.Rotate(Quaternion.Inverse(SceneSpace.ToScene(_frames.BodyFixedToInertial(body, time))));

        /// <summary>
        /// The companion's place, size and rotation, and the sunlight it reflects to the focus: (R/d)²·Φ(α), Φ the Lambert sphere's
        /// phase law (sin α + (π − α) cos α)/π, α the angle at the companion between the Sun and the focus.
        /// </summary>
        void UpdateCompanion(double time)
        {
            Vector3d toCompanion = _origin.OffsetTo(_companion, Vector3d.Zero);
            double distance = toCompanion.Magnitude;
            double radius = _bodies.Get(_companion).Radius;
            double angularDiameter = 2.0 * System.Math.Asin(MathD.Clamp(radius / distance, 0.0, 1.0));
            Vector3d companionToSun = _origin.OffsetTo(_bodies.Root, Vector3d.Zero) - toCompanion;
            double phase = Vector3d.Angle(companionToSun, -toCompanion);
            double phaseLaw = (System.Math.Sin(phase) + (System.Math.PI - phase) * System.Math.Cos(phase)) / System.Math.PI;
            double reflected = radius * radius / (distance * distance) * phaseLaw;
            _sky.SetCompanion(SceneSpace.ToScene(toCompanion / distance), (float)(angularDiameter * MathD.RadiansToDegrees),
                BodyFromScene(_companion, time), (float)reflected);
        }

        /// <summary>Anchors the planet shader's tiled ground detail and the site's coast to the launch site's surface frame.</summary>
        void UpdateGroundDetail(BodyId planet, double time)
        {
            if (planet != _site.Body)
            {
                _sky.SetGroundDetail(GroundDetailAnchor.None);
                return;
            }

            SurfaceSiteFrame frame = _site.FrameAt(time);
            Vector3d fromSite = _origin.Position - frame.Position;
            double east = Vector3d.Dot(fromSite, frame.East);
            double north = Vector3d.Dot(fromSite, frame.North);
            _sky.SetGroundDetail(new GroundDetailAnchor(SceneSpace.ToScene(frame.East), SceneSpace.ToScene(frame.North),
                new Vector2((float)(east % _settings.DetailWrap), (float)(north % _settings.DetailWrap)), new Vector2((float)east, (float)north), 1f,
                (float)_site.CoastOffsetEast, (float)_site.CoastRange));
        }

        void ChangeBodies(SkyBodies bodies)
        {
            if (bodies.Planet != _planet)
            {
                SkyPlanetProfile profile = _presentation.Get(bodies.Planet).SkyProfile;
                _sky.SetPlanet(profile, (float)bodies.PlanetRadius);
                _sky.SetStars(_starsFromScene);
                Airless = profile.AirDensity <= 0f;
                _planet = bodies.Planet;
                Changed = true;
            }

            _companion = bodies.Companion;
            _sky.SetCompanionBody(_companion.IsNone ? null : _presentation.Get(_companion).SkyProfile);
        }
    }
}
