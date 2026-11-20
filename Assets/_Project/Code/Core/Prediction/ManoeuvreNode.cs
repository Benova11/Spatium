using System;
using Spatium.Core.Math;

namespace Spatium.Core.Prediction
{
    /// <summary>
    /// A planned impulsive burn: at <see cref="Time"/>, add a delta-v expressed in the <see cref="ManoeuvreBasis"/>
    /// of the state at that instant (whatever the reference body is then).
    /// </summary>
    public readonly struct ManoeuvreNode : IEquatable<ManoeuvreNode>
    {
        /// <summary>Simulation time of the burn, s since J2000.</summary>
        public readonly double Time;

        /// <summary>Delta-v along the velocity, m/s.</summary>
        public readonly double Prograde;

        /// <summary>Delta-v along the orbit normal, m/s.</summary>
        public readonly double Normal;

        /// <summary>Delta-v along radial-out, m/s.</summary>
        public readonly double Radial;

        public ManoeuvreNode(double time, double prograde, double normal, double radial)
        {
            Time = time;
            Prograde = prograde;
            Normal = normal;
            Radial = radial;
        }

        /// <summary>The total delta-v magnitude, m/s.</summary>
        public double DeltaVMagnitude => System.Math.Sqrt(Prograde * Prograde + Normal * Normal + Radial * Radial);

        /// <summary>The delta-v as an inertial vector in <paramref name="basis"/>.</summary>
        public Vector3d DeltaVIn(ManoeuvreBasis basis) => basis.ToInertial(Prograde, Normal, Radial);

        public bool Equals(ManoeuvreNode other) =>
            Time.Equals(other.Time) && Prograde.Equals(other.Prograde) && Normal.Equals(other.Normal) && Radial.Equals(other.Radial);

        public override bool Equals(object obj) => obj is ManoeuvreNode other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(Time, Prograde, Normal, Radial);
        public static bool operator ==(ManoeuvreNode a, ManoeuvreNode b) => a.Equals(b);
        public static bool operator !=(ManoeuvreNode a, ManoeuvreNode b) => !a.Equals(b);
    }
}
