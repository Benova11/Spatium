using Spatium.Core.Atmosphere;
using Spatium.Core.Bodies;
using Spatium.Core.Math;

namespace Spatium.Core.Aerodynamics
{
    /// <summary>The reference <see cref="IFlightConditions"/>: the atmosphere model at the altitude above the reference radius, the air co-rotating with the body.</summary>
    public sealed class FlightConditionsCalculator : IFlightConditions
    {
        readonly IBodyCatalog _catalog;
        readonly IBodyFrames _frames;
        readonly IAtmosphereModel _atmosphere;

        public FlightConditionsCalculator(IBodyCatalog catalog, IBodyFrames frames, IAtmosphereModel atmosphere)
        {
            _catalog = catalog;
            _frames = frames;
            _atmosphere = atmosphere;
        }

        public FlightConditions For(BodyId body, Vector3d position, Vector3d velocity, QuaternionD attitude)
        {
            Vector3d airVelocity = velocity - _frames.RotationVelocityAt(body, position);
            double airSpeed = airVelocity.Magnitude;
            double altitude = position.Magnitude - _catalog.Get(body).Radius;
            AtmosphereSample air = _atmosphere.At(body, altitude);
            double angleOfAttack = 0;
            if (airSpeed > 0)
            {
                Vector3d nose = attitude.Rotate(Vector3d.UnitZ);
                angleOfAttack = System.Math.Acos(MathD.Clamp(Vector3d.Dot(nose, airVelocity) / airSpeed, -1, 1));
            }

            double mach = air.SpeedOfSound > 0 ? airSpeed / air.SpeedOfSound : 0;
            return new FlightConditions(altitude, air, airVelocity, airSpeed, mach, 0.5 * air.Density * airSpeed * airSpeed, angleOfAttack);
        }
    }
}
