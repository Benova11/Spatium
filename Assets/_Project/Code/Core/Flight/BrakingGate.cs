using Spatium.Core.Math;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// The high gate as BRAKING flies to it (<see cref="IBrakingGuidance"/>): its inertial position and velocity (the body's rotation
    /// included) at the predicted arrival, and the approach's downrange unit there (level, inertial). SI, the body's inertial frame.
    /// </summary>
    public readonly struct BrakingGate
    {
        public BrakingGate(Vector3d position, Vector3d velocity, Vector3d downrange)
        {
            Position = position;
            Velocity = velocity;
            Downrange = downrange;
        }

        public Vector3d Position { get; }

        public Vector3d Velocity { get; }

        public Vector3d Downrange { get; }
    }
}
