using Spatium.Core.Math;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// Points the nose (+Z) along a direction source (times <c>sign</c>: +1 along, −1 against) by the shortest turn from
    /// the current attitude, leaving roll free — or, with <see cref="ControlInput.RollReference"/>, rolled so that +X lies along the
    /// reference's part square to the nose (free when the reference is along the nose).
    /// </summary>
    public sealed class PointAlongAttitude : IAttitudeTarget
    {
        /// <summary>A roll reference within ~5.7° of the nose (its square part under 0.1 of a unit) leaves the roll free: its direction is ill-defined there.</summary>
        const double RollFree = 0.1;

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

            Vector3d nose = vehicle.Attitude.Rotate(Vector3d.UnitZ), z = direction.Normalized;
            Vector3d reference = input.RollReference - z * Vector3d.Dot(input.RollReference, z);
            if (reference.SqrMagnitude < RollFree * RollFree)
            {
                command = AttitudeCommand.Hold((QuaternionD.FromTo(nose, direction) * vehicle.Attitude).Normalized);
                return true;
            }

            Vector3d x = reference.Normalized;
            command = AttitudeCommand.Hold(QuaternionD.FromBasis(x, Vector3d.Cross(z, x), z).Normalized);
            return true;
        }
    }
}
