using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.VehicleSystems;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// The reference <see cref="ILandingAzimuth"/>: the Sun's direction (<see cref="ISunlight"/>) laid into the local horizontal (û the radial),
    /// then turned about û by <see cref="DescentSettings.LandingBoomFromSun"/> — 90° puts the booms square to the Sun's azimuth, so a horizontal
    /// boom is square to the Sun itself (sin ψ = 1 whatever its elevation). Within ~0.6° of the zenith (a horizontal part under 0.01) no azimuth.
    /// </summary>
    public sealed class LandingAzimuth : ILandingAzimuth
    {
        const double ZenithFree = 1e-2;

        readonly ISunlight _sunlight;
        readonly DescentSettings _settings;

        public LandingAzimuth(ISunlight sunlight, DescentSettings settings)
        {
            _sunlight = sunlight;
            _settings = settings;
        }

        public Vector3d BoomDirection(BodyId body, Vector3d position, double time)
        {
            Vector3d up = position.Normalized;
            Vector3d sun = _sunlight.At(body, position, time).Direction;
            Vector3d level = sun - up * Vector3d.Dot(sun, up);
            if (level.SqrMagnitude < ZenithFree * ZenithFree)
            {
                return Vector3d.Zero;
            }

            return QuaternionD.AxisAngle(up, _settings.LandingBoomFromSun).Rotate(level.Normalized);
        }
    }
}
