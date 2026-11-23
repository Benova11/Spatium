using Spatium.Core.Math;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;
using Spatium.Core.VehicleSystems;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// The SUN hold (M6): the vehicle's +Y toward the Sun (<see cref="ISunlight"/>: from the reference body, the time now) and the nose turned the
    /// shortest way into the plane square to the Sun line. One-axis-tracking wings on booms along ±X then see the Sun square (sin ψ = 1) — the
    /// wing model turns each wing about its boom, so the only bad attitudes are a boom along the Sun line. The Sun moves ≈ 1°/day: a settled hold
    /// is on rails, and the slight drift does not matter to the wings.
    /// </summary>
    public sealed class SunAttitude : IAttitudeTarget
    {
        readonly UniverseState _universe;
        readonly ISunlight _sunlight;

        public SunAttitude(UniverseState universe, ISunlight sunlight)
        {
            _universe = universe;
            _sunlight = sunlight;
        }

        public bool TryGetTarget(VehicleState vehicle, in ControlInput input, out AttitudeCommand command)
        {
            Vector3d sun = _sunlight.At(vehicle.ReferenceBody, vehicle.Position, _universe.Time).Direction;
            Vector3d nose = vehicle.Attitude.Rotate(Vector3d.UnitZ);
            Vector3d square = nose - sun * Vector3d.Dot(nose, sun);
            if (square.SqrMagnitude < 1e-12)
            {
                square = Vector3d.Cross(sun, Vector3d.UnitX).SqrMagnitude > 1e-12 ? Vector3d.Cross(sun, Vector3d.UnitX) : Vector3d.Cross(sun, Vector3d.UnitY);
            }

            Vector3d z = square.Normalized, y = sun, x = Vector3d.Cross(y, z);
            command = AttitudeCommand.Hold(QuaternionD.FromBasis(x, y, z).Normalized);
            return true;
        }
    }
}
