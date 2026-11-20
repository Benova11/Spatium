using Spatium.Core.Math;

namespace Spatium.Core.Orbits
{
    /// <summary>Position (m) and velocity (m/s) in a body-centred inertial frame.</summary>
    public readonly struct StateVector
    {
        public readonly Vector3d Position;
        public readonly Vector3d Velocity;

        public StateVector(Vector3d position, Vector3d velocity)
        {
            Position = position;
            Velocity = velocity;
        }
    }
}
