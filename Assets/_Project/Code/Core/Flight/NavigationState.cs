using Spatium.Core.Bodies;
using Spatium.Core.Math;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// What powered guidance knows of its vehicle at one cycle (SI, the reference body's inertial frame): the time, the
    /// centre-of-mass state and the sensed Δv (<c>VehicleState.SensedDeltaV</c>, what the accelerometers have integrated).
    /// </summary>
    public readonly struct NavigationState
    {
        public NavigationState(BodyId body, double time, Vector3d position, Vector3d velocity, Vector3d sensedDeltaV)
        {
            Body = body;
            Time = time;
            Position = position;
            Velocity = velocity;
            SensedDeltaV = sensedDeltaV;
        }

        public BodyId Body { get; }
        public double Time { get; }
        public Vector3d Position { get; }
        public Vector3d Velocity { get; }
        public Vector3d SensedDeltaV { get; }
    }
}
