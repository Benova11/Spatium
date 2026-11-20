using Spatium.Core.Bodies;
using Spatium.Gameplay.Space;

namespace Spatium.Gameplay.Vehicles
{
    /// <inheritdoc cref="IVehicleEnvironment"/>
    public sealed class VehicleEnvironment : IVehicleEnvironment
    {
        readonly IAirFractionSource _air;
        readonly ScenePresentationSettings _settings;

        public VehicleEnvironment(IAirFractionSource air, IOriginShift originShift, ScenePresentationSettings settings)
        {
            _air = air;
            _settings = settings;
            OriginShift = originShift;
        }

        public IOriginShift OriginShift { get; }

        public double LocalRange => _settings.VehicleRange;

        public float AirFraction(BodyId body, double radius) => _air.AirFraction(body, radius);

        public float PlumeExpansion(BodyId body, double radius) =>
            PlumeExpansionOf(_air.PressureFraction(body, radius), _settings.PlumeOpenPressureDecades);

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
