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
    /// companion's place, size, rotation and the light it reflects, the Sun from the ephemeris, the camera operator's
    /// exposure and how far the Sun's shadows reach.
    /// </summary>
    public sealed class SkyPresenter : IFramePresenter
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
        bool _airless;
        double _exposure = -1;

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

        public void Present(float frameSeconds)
        {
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
            _sky.SetSun(SceneSpace.ToScene(toSun));
            UpdateExposure(planet, toSun, altitude, frameSeconds);
            _sky.SetShadowRange((float)System.Math.Min(_settings.MaxShadowRange, System.Math.Max(0.0, altitude) * _settings.ShadowRangePerAltitude));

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

        /// <summary>
        /// The camera operator: exposes for sunlight when the focus is lit and opens up in the planet's shadow. The lit fraction
        /// falls off over the last kilometres before the sun-ray grazes the surface (twilight). Near the ground of an airless body
        /// a bias trims for the regolith: lunar-Lambert ground seen at a low angle is about as bright at any Sun elevation, so the
        /// operator does not open up for a low Sun.
        /// </summary>
        void UpdateExposure(BodyId planet, Vector3d toSun, double altitude, float frameSeconds)
        {
            Vector3d position = _origin.Position;
            double radius = _bodies.Get(planet).Radius;
            double along = Vector3d.Dot(position, toSun);
            // The light source never shadows itself: only a planet between the focus and the Sun does.
            double clearance = along >= 0 || planet == _bodies.Root ? double.MaxValue : (position - toSun * along).Magnitude - radius;
            double lit = MathD.Clamp01((clearance + _settings.TwilightDepth) / (2.0 * _settings.TwilightDepth));
            double sunlit = _settings.SunlitExposure;
            if (_airless)
            {
                sunlit += _settings.AirlessSurfaceBias * (1.0 - MathD.Clamp01(altitude / _settings.AirlessSurfaceCeiling));
            }

            double target = MathD.Lerp(_settings.ShadowExposure, sunlit, lit);
            double blend = 1.0 - System.Math.Exp(-frameSeconds / _settings.AdaptationSeconds);
            _exposure = _exposure < 0 ? target : MathD.Lerp(_exposure, target, blend);
            _sky.SetExposure((float)_exposure);
        }

        void ChangeBodies(SkyBodies bodies)
        {
            if (bodies.Planet != _planet)
            {
                SkyPlanetProfile profile = _presentation.Get(bodies.Planet).SkyProfile;
                _sky.SetPlanet(profile, (float)bodies.PlanetRadius);
                _sky.SetStars(_starsFromScene);
                _airless = profile.AirDensity <= 0f;
                _planet = bodies.Planet;
            }

            _companion = bodies.Companion;
            _sky.SetCompanionBody(_companion.IsNone ? null : _presentation.Get(_companion).SkyProfile);
            _exposure = -1;
        }
    }
}
