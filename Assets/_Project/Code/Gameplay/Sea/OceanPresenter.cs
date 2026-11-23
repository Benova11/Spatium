using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Terrain;
using Spatium.Gameplay.Bodies;
using Spatium.Gameplay.Session;
using Spatium.Gameplay.Sky;
using Spatium.Gameplay.Space;
using UnityEngine;

namespace Spatium.Gameplay.Sea
{
    /// <summary>
    /// The sea (Sprint 5 T7): over a body with a land/sea mask, keeps the waves and their body-fixed pattern frame current for every shader
    /// (the sky planet's far ocean and the near surface: one sea), and draws the near ocean surface — a mesh on Core's sea-level sphere
    /// (the datum: its mean height is Core's sea level) under the focus, reaching past the horizon — fading it in over water as the focus
    /// descends (<see cref="OceanSettings"/>). Over land, or above the fade-in, nothing changes. Runs after the sky (the planet's pose)
    /// and before the vehicles (the floating capsule reads <see cref="IOceanFrame"/>).
    /// <para>The pattern is anchored to the turning body: a body-fixed point (re-chosen only when the focus is far from it, the old one's pattern carried over), the
    /// focus's offset from it measured along the local east and north and wrapped by the tile period in double, so the waves stay put on
    /// the sea and the shaders' coordinates stay small.</para>
    /// </summary>
    public sealed class OceanPresenter : IFramePresenter, IOceanFrame
    {
        readonly IFloatingOrigin _origin;
        readonly IBodyCatalog _bodies;
        readonly IBodyFrames _frames;
        readonly ILandSeaMaskSource _masks;
        readonly OceanWaves _waves;
        readonly OceanSettings _settings;
        readonly ISeaViews _views;
        readonly SkySettings _sky;
        readonly Vector4 _off = Vector4.zero;

        BodyId _anchorBody = BodyId.None;
        Vector3d _anchor;
        Vector2d _originPattern;
        // The pattern carried over from earlier anchors (so a re-anchor does not move the waves), m, wrapped.
        double _carryEast, _carryNorth;

        public OceanPresenter(IFloatingOrigin origin, ISolarSystem solarSystem, ILandSeaMaskSource masks, OceanWaves waves, OceanSettings settings,
            ISeaViews views, SkySettings sky)
        {
            _origin = origin;
            _bodies = solarSystem.Bodies;
            _frames = solarSystem.Frames;
            _masks = masks;
            _waves = waves;
            _settings = settings;
            _views = views;
            _sky = sky;
        }

        public bool Active { get; private set; }

        public double Time => _origin.Time;

        public Vector3 Up { get; private set; } = Vector3.up;

        public Vector3 East { get; private set; } = Vector3.right;

        public Vector3 North { get; private set; } = Vector3.forward;

        public float Sunlight { get; private set; }

        Vector3 _nadir;

        public Vector2 PatternOf(Vector3 scenePosition) =>
            new Vector2((float)(_originPattern.X + Vector3.Dot(scenePosition, East)), (float)(_originPattern.Y + Vector3.Dot(scenePosition, North)));

        public Vector3 SeaLevelUnder(Vector3 scenePosition) => scenePosition - Up * Vector3.Dot(scenePosition - _nadir, Up);

        public void Present(float frameSeconds)
        {
            BodyId body = _origin.Body;
            OceanSurfaceView view = _views.Ocean;
            if (!_masks.TryGet(body, out LandSeaMask mask))
            {
                Active = false;
                view.SetVisible(false);
                view.SetSea(_waves.WaveA, _waves.WaveB, Vector3.right, Vector3.forward, Vector2.zero, _off);
                return;
            }

            double time = _origin.Time;
            double radius = _bodies.Get(body).Radius;
            Vector3d position = _origin.Position;
            double altitude = position.Magnitude - radius;
            QuaternionD inertialFromBody = _frames.BodyFixedToInertial(body, time);
            Vector3d positionBody = inertialFromBody.Inverse.Rotate(position);
            GeodeticCoordinate here = _frames.ToGeodetic(body, position, time);
            QuaternionD local = _frames.LocalFrameToInertial(body, new GeodeticCoordinate(here.Latitude, here.Longitude, 0.0), time);
            Vector3d eastInertial = local.Rotate(Vector3d.UnitX), northInertial = local.Rotate(Vector3d.UnitY), upInertial = local.Rotate(Vector3d.UnitZ);

            // The pattern: the focus's offset from a body-fixed anchor along the local east and north, wrapped by the tile.
            Vector3d upBody = positionBody.Normalized;
            Vector3d eastBody = inertialFromBody.Inverse.Rotate(eastInertial), northBody = inertialFromBody.Inverse.Rotate(northInertial);
            double period = _waves.TilePeriod;
            if (_anchorBody != body)
            {
                _anchorBody = body;
                _anchor = upBody;
                _carryEast = _carryNorth = 0.0;
            }
            else if ((upBody - _anchor).Magnitude * radius > _settings.ReanchorDistance)
            {
                // A new anchor under the focus: what the old one gave here is carried, so the waves stay where they were.
                Vector3d fromOld = positionBody - _anchor * radius;
                _carryEast = Wrap(_carryEast + Vector3d.Dot(fromOld, eastBody), period);
                _carryNorth = Wrap(_carryNorth + Vector3d.Dot(fromOld, northBody), period);
                _anchor = upBody;
            }

            Vector3d fromAnchor = positionBody - _anchor * radius;
            _originPattern = new Vector2d(Wrap(_carryEast + Vector3d.Dot(fromAnchor, eastBody), period),
                Wrap(_carryNorth + Vector3d.Dot(fromAnchor, northBody), period));

            East = SceneSpace.ToScene(eastInertial);
            North = SceneSpace.ToScene(northInertial);
            Up = SceneSpace.ToScene(upInertial);
            _nadir = _origin.ToScene(body, position.Normalized * radius);
            Active = true;

            Vector3d toSun = _origin.OffsetTo(_bodies.Root, Vector3d.Zero).Normalized;
            Sunlight = (float)SeaSunlight(Vector3d.Dot(toSun, upInertial), _sky.SunIlluminance);

            // The far ocean in the sky planet's shader is textured within a few hundred kilometres of the ground.
            float far = (float)MathD.Clamp01((_settings.FarOceanTop - altitude) / System.Math.Max(1.0, _settings.FarOceanFade));
            _waves.Advance(time);
            view.SetSea(_waves.WaveA, _waves.WaveB, East, North, new Vector2((float)_originPattern.X, (float)_originPattern.Y),
                new Vector4(_waves.Count, _waves.VertexCount, far, _waves.CapillarySlope));

            float opacity = Mathf.Clamp01((_settings.FadeInTop - (float)altitude) / Mathf.Max(1f, _settings.FadeInTop - _settings.FadeInBottom));
            if (opacity <= 0f || !NearWater(mask, here, radius))
            {
                view.SetVisible(false);
                return;
            }

            view.SetVisible(true);
            view.SetPose(_nadir, East, Up);
            Matrix4x4 bodyFromScene = Matrix4x4.Rotate(Quaternion.Inverse(SceneSpace.ToScene(inertialFromBody)));
            view.SetLook(opacity * opacity * (3f - 2f * opacity), (float)radius, bodyFromScene, null);
        }

        /// <summary>Water at the nadir or within the search radius north, south, east or west of it (the mask's cells are kilometres wide).</summary>
        bool NearWater(LandSeaMask mask, GeodeticCoordinate here, double radius)
        {
            double step = _settings.WaterSearchRadius / radius;
            double east = step / System.Math.Max(0.05, System.Math.Cos(here.Latitude));
            return mask.IsWater(here.Latitude, here.Longitude) || mask.IsWater(here.Latitude + step, here.Longitude)
                   || mask.IsWater(here.Latitude - step, here.Longitude) || mask.IsWater(here.Latitude, here.Longitude + east)
                   || mask.IsWater(here.Latitude, here.Longitude - east);
        }

        /// <summary>
        /// Sunlight on a level sea, lux, at the Sun's elevation sine <paramref name="sinElevation"/>: the direct beam through the air
        /// (Meinel's transmittance 0.7^(m^0.678) with Kasten–Young's air mass m) and the sky's diffuse share; fading through civil
        /// twilight to none. An approximation for the spray's brightness only — the surface itself is lit by HDRP.
        /// </summary>
        static double SeaSunlight(double sinElevation, double illuminance)
        {
            double degrees = System.Math.Asin(MathD.Clamp(sinElevation, -1.0, 1.0)) * MathD.RadiansToDegrees;
            if (degrees < -6.0)
            {
                return 0.0;
            }

            double up = System.Math.Max(0.0, sinElevation);
            double mass = 1.0 / (up + 0.50572 * System.Math.Pow(System.Math.Max(0.0, degrees) + 6.07995, -1.6364));
            double direct = illuminance * up * System.Math.Pow(0.7, System.Math.Pow(mass, 0.678));
            double diffuse = 0.11 * illuminance * System.Math.Sqrt(up) + 0.004 * illuminance * MathD.Clamp01((degrees + 6.0) / 6.0);
            return direct + diffuse;
        }

        static double Wrap(double value, double period)
        {
            double wrapped = value % period;
            return wrapped < 0 ? wrapped + period : wrapped;
        }

        readonly struct Vector2d
        {
            public Vector2d(double x, double y)
            {
                X = x;
                Y = y;
            }

            public double X { get; }
            public double Y { get; }
        }
    }
}
