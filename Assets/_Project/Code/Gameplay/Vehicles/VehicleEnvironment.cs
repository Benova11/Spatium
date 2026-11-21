using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Terrain;
using Spatium.Gameplay.Bodies;
using Spatium.Gameplay.Space;

namespace Spatium.Gameplay.Vehicles
{
    /// <inheritdoc cref="IVehicleEnvironment"/>
    public sealed class VehicleEnvironment : IVehicleEnvironment
    {
        readonly IAirFractionSource _air;
        readonly ScenePresentationSettings _settings;
        readonly IHeightFieldSource _fields;
        readonly ITerrainModel _terrain;
        readonly IBodyFrames _frames;
        readonly IBodyCatalog _bodies;
        readonly IEphemeris _ephemeris;
        readonly Spatium.Gameplay.Cameras.ICameraPose _camera;

        public VehicleEnvironment(IAirFractionSource air, IOriginShift originShift, ScenePresentationSettings settings, IHeightFieldSource fields,
            ITerrainModel terrain, ISolarSystem solarSystem, Spatium.Gameplay.Cameras.ICameraPose camera)
        {
            _camera = camera;
            _air = air;
            _settings = settings;
            _fields = fields;
            _terrain = terrain;
            _frames = solarSystem.Frames;
            _bodies = solarSystem.Bodies;
            _ephemeris = solarSystem.Ephemeris;
            OriginShift = originShift;
        }

        public IOriginShift OriginShift { get; }

        public double LocalRange => _settings.VehicleRange;

        public float AirFraction(BodyId body, double radius) => _air.AirFraction(body, radius);

        public float PlumeExpansion(BodyId body, double radius) =>
            PlumeExpansionOf(_air.PressureFraction(body, radius), _settings.PlumeOpenPressureDecades);

        public bool TryGetDustGround(BodyId body, Vector3d nozzle, double time, out DustGround dust)
        {
            dust = default;
            if (!_fields.TryGet(body, out _) || _air.PressureFraction(body, nozzle.Magnitude) > 0f)
            {
                return false;
            }

            GeodeticCoordinate under = _frames.ToGeodetic(body, nozzle, time);
            double groundHeight = _terrain.HeightAt(body, under);
            double height = under.Altitude - groundHeight;
            if (!(height < _settings.DustOnsetHeight))
            {
                return false;
            }

            Vector3d up = _frames.BodyFixedToInertial(body, time).Rotate(_terrain.NormalAt(body, under));
            Vector3d ground = nozzle.Normalized * (_bodies.Get(body).Radius + groundHeight);
            // Strength falls with height as the jet spreads: (1 − h/h₀)², so it builds up over the last tens of metres.
            double fraction = 1.0 - System.Math.Max(0.0, height) / _settings.DustOnsetHeight;
            double gravity = _bodies.Get(body).GravitationalParameter / ground.SqrMagnitude;
            // Grains above sunlit ground are sunlit; at the terminator they fade with the Sun's last degrees.
            Vector3d toSun = (_ephemeris.StateRelativeTo(_bodies.Root, body, time).Position - ground).Normalized;
            double sunlight = MathD.Clamp01(Vector3d.Dot(toSun, ground.Normalized) / _settings.DustSunlitElevationSine);
            // Fine grains scatter forward: looking toward the Sun through the sheet, it glows (the camera's view against the Sun).
            double toward = System.Math.Max(0.0, UnityEngine.Vector3.Dot(_camera.Forward, Spatium.Gameplay.Space.SceneSpace.ToScene(toSun)));
            sunlight *= 1.0 + _settings.DustForwardScatter * System.Math.Pow(toward, _settings.DustForwardScatterPower);
            dust = new DustGround(ground, up, (float)(fraction * fraction), (float)gravity, (float)sunlight);
            return true;
        }

        /// <summary>The rule of <see cref="IVehicleEnvironment.PlumeExpansion"/> for a pressure fraction (0..1); pure.</summary>
        public static float PlumeExpansionOf(float pressureFraction, double openDecades)
        {
            if (!(pressureFraction > 0f) || !(openDecades > 0))
            {
                return 1f;
            }

            double decades = -System.Math.Log10(System.Math.Min(1.0, pressureFraction));
            return (float)System.Math.Min(1.0, decades / openDecades);
        }
    }
}
