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

        public VehicleEnvironment(IAirFractionSource air, IOriginShift originShift, ScenePresentationSettings settings, IHeightFieldSource fields,
            ITerrainModel terrain, ISolarSystem solarSystem)
        {
            _air = air;
            _settings = settings;
            _fields = fields;
            _terrain = terrain;
            _frames = solarSystem.Frames;
            _bodies = solarSystem.Bodies;
            OriginShift = originShift;
        }

        public IOriginShift OriginShift { get; }

        public double LocalRange => _settings.VehicleRange;

        public float AirFraction(BodyId body, double radius) => _air.AirFraction(body, radius);

        public float PlumeExpansion(BodyId body, double radius) =>
            PlumeExpansionOf(_air.PressureFraction(body, radius), _settings.PlumeOpenPressureDecades);

        public bool TryGetDustGround(BodyId body, Vector3d nozzle, double time, out Vector3d ground, out Vector3d up, out float strength)
        {
            ground = up = Vector3d.Zero;
            strength = 0f;
            if (!_fields.TryGet(body, out _) || _air.PressureFraction(body, nozzle.Magnitude) > 0f)
            {
                return false;
            }

            GeodeticCoordinate under = _frames.ToGeodetic(body, nozzle, time);
            double height = under.Altitude - _terrain.HeightAt(body, under);
            if (!(height < _settings.DustOnsetHeight))
            {
                return false;
            }

            up = _frames.BodyFixedToInertial(body, time).Rotate(_terrain.NormalAt(body, under));
            ground = nozzle.Normalized * (_bodies.Get(body).Radius + _terrain.HeightAt(body, under));
            // Strength falls with height as the jet spreads: (1 − h/h₀)², so it builds up over the last tens of metres.
            double fraction = 1.0 - System.Math.Max(0.0, height) / _settings.DustOnsetHeight;
            strength = (float)(fraction * fraction);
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
