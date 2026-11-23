using Spatium.Core.Math;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// Points the nose (+Z) along a direction source (times <c>sign</c>: +1 along, −1 against) by the shortest turn from
    /// the current attitude, leaving roll free.
    /// </summary>
    public sealed class PointAlongAttitude : IAttitudeTarget
    {
        readonly IDirectionSource _source;
        readonly double _sign;

        public PointAlongAttitude(IDirectionSource source, double sign)
        {
            _source = source;
            _sign = sign;
        }

        public bool TryGetTarget(VehicleState vehicle, in ControlInput input, out AttitudeCommand command)
        {
            Vector3d direction = _source.Direction(vehicle, in input) * _sign;
            if (direction.SqrMagnitude < 1e-24)
            {
                command = AttitudeCommand.Hold(vehicle.Attitude);
                return false;
            }

            Vector3d nose = vehicle.Attitude.Rotate(Vector3d.UnitZ);
            command = AttitudeCommand.Hold((QuaternionD.FromTo(nose, direction) * vehicle.Attitude).Normalized);
            return true;
        }
    }
}
