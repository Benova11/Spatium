using Spatium.Core.Atmosphere;
using Spatium.Core.Bodies;

namespace Spatium.Gameplay.Vehicles
{
    /// <summary>
    /// <see cref="IAirFractionSource"/> over Core's <see cref="IAtmosphereModel"/>: the air at the vehicle's altitude above the
    /// body's reference radius divided by the air at the datum (<c>At(body, 0)</c>). Allocation-free.
    /// </summary>
    public sealed class AtmosphereAirSource : IAirFractionSource
    {
        readonly IBodyCatalog _bodies;
        readonly IAtmosphereModel _atmosphere;

        public AtmosphereAirSource(IBodyCatalog bodies, IAtmosphereModel atmosphere)
        {
            _bodies = bodies;
            _atmosphere = atmosphere;
        }

        public float AirFraction(BodyId body, double radius)
        {
            double seaLevel = _atmosphere.At(body, 0.0).Density;
            return seaLevel > 0 ? Fraction(_atmosphere.At(body, Altitude(body, radius)).Density / seaLevel) : 0f;
        }

        public float PressureFraction(BodyId body, double radius)
        {
            double seaLevel = _atmosphere.At(body, 0.0).Pressure;
            return seaLevel > 0 ? Fraction(_atmosphere.At(body, Altitude(body, radius)).Pressure / seaLevel) : 0f;
        }

        double Altitude(BodyId body, double radius) => radius - _bodies.Get(body).Radius;

        static float Fraction(double ratio) => (float)System.Math.Min(1.0, System.Math.Max(0.0, ratio));
    }
}
