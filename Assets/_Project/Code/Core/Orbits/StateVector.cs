using System;
using Spatium.Core.Math;

namespace Spatium.Core.Orbits
{
    /// <summary>
    /// Position (m) and velocity (m/s) in a body-centred inertial frame. The frame (which body) is named by
    /// whoever holds the state; the axes are always the shared J2000 ecliptic axes.
    /// </summary>
    public readonly struct StateVector : IEquatable<StateVector>
    {
        /// <summary>Position relative to the body centre, m.</summary>
        public readonly Vector3d Position;

        /// <summary>Velocity relative to the body centre, m/s.</summary>
        public readonly Vector3d Velocity;

        public StateVector(Vector3d position, Vector3d velocity)
        {
            Position = position;
            Velocity = velocity;
        }

        /// <summary>The state at the origin, at rest.</summary>
        public static StateVector Zero => new StateVector(Vector3d.Zero, Vector3d.Zero);

        /// <summary>Componentwise sum — re-expresses a state when <paramref name="b"/> is the old origin's state in the new frame.</summary>
        public static StateVector operator +(StateVector a, StateVector b) =>
            new StateVector(a.Position + b.Position, a.Velocity + b.Velocity);

        /// <summary>Componentwise difference — the state of <paramref name="a"/> relative to <paramref name="b"/>.</summary>
        public static StateVector operator -(StateVector a, StateVector b) =>
            new StateVector(a.Position - b.Position, a.Velocity - b.Velocity);

        public bool Equals(StateVector other) => Position.Equals(other.Position) && Velocity.Equals(other.Velocity);
        public override bool Equals(object obj) => obj is StateVector other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(Position, Velocity);
        public static bool operator ==(StateVector a, StateVector b) => a.Equals(b);
        public static bool operator !=(StateVector a, StateVector b) => !a.Equals(b);
        public override string ToString() => $"r={Position} v={Velocity}";
    }
}
