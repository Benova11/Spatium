using System;
using Spatium.Core.Bodies;
using Spatium.Core.Math;

namespace Spatium.Core.Prediction
{
    /// <summary>
    /// A planned impulsive burn (M4 brief §B): <c>(t_n, Δv_P, Δv_N, Δv_R, frameBody)</c>. At <see cref="Time"/> the delta-v
    /// is added along the <see cref="ManoeuvreBasis"/> of the state relative to <see cref="FrameBody"/> — the body that owns
    /// the predicted patch containing <see cref="Time"/> when the node was placed (under n-body: the predictor's dominant
    /// body, a role per ADR-0013). Recording the body keeps the planned inertial vector fixed when an edit elsewhere moves an
    /// SOI boundary past the node (Finding 4). <see cref="BodyId.None"/> means "whichever body owns the patch at
    /// <see cref="Time"/>" (the pre-M4 behaviour, for hand-built nodes in tests). An immutable value.
    /// </summary>
    public readonly struct ManoeuvreNode : IEquatable<ManoeuvreNode>
    {
        /// <summary>Stable id within its flight plan (never reused by that plan); 0 for a node outside a plan.</summary>
        public readonly int Id;

        /// <summary>Simulation time of the burn, s since J2000.</summary>
        public readonly double Time;

        /// <summary>The body whose BCI frame the basis is built in; <see cref="BodyId.None"/> = the patch's body at <see cref="Time"/>.</summary>
        public readonly BodyId FrameBody;

        /// <summary>Delta-v along the velocity, m/s.</summary>
        public readonly double Prograde;

        /// <summary>Delta-v along the orbit normal, m/s.</summary>
        public readonly double Normal;

        /// <summary>Delta-v along radial-out, m/s.</summary>
        public readonly double Radial;

        public ManoeuvreNode(int id, double time, BodyId frameBody, double prograde, double normal, double radial)
        {
            Id = id;
            Time = time;
            FrameBody = frameBody;
            Prograde = prograde;
            Normal = normal;
            Radial = radial;
        }

        /// <summary>The total delta-v magnitude, m/s.</summary>
        public double DeltaVMagnitude => System.Math.Sqrt(Prograde * Prograde + Normal * Normal + Radial * Radial);

        /// <summary>The delta-v as an inertial vector in <paramref name="basis"/>.</summary>
        public Vector3d DeltaVIn(ManoeuvreBasis basis) => basis.ToInertial(Prograde, Normal, Radial);

        /// <summary>This node at another time (components and frame body kept).</summary>
        public ManoeuvreNode WithTime(double time) => new ManoeuvreNode(Id, time, FrameBody, Prograde, Normal, Radial);

        /// <summary>This node with other components (time and frame body kept).</summary>
        public ManoeuvreNode WithComponents(double prograde, double normal, double radial) =>
            new ManoeuvreNode(Id, Time, FrameBody, prograde, normal, radial);

        /// <summary>This node re-anchored: another time, frame body and components (the editor keeps the inertial vector).</summary>
        public ManoeuvreNode WithAnchor(double time, BodyId frameBody, double prograde, double normal, double radial) =>
            new ManoeuvreNode(Id, time, frameBody, prograde, normal, radial);

        public bool Equals(ManoeuvreNode other) =>
            Id == other.Id && Time.Equals(other.Time) && FrameBody == other.FrameBody && Prograde.Equals(other.Prograde) &&
            Normal.Equals(other.Normal) && Radial.Equals(other.Radial);

        public override bool Equals(object obj) => obj is ManoeuvreNode other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(Id, Time, FrameBody, Prograde, Normal, Radial);
        public static bool operator ==(ManoeuvreNode a, ManoeuvreNode b) => a.Equals(b);
        public static bool operator !=(ManoeuvreNode a, ManoeuvreNode b) => !a.Equals(b);
        public override string ToString() => $"node {Id} @ {Time:R} [{FrameBody}] P={Prograde:R} N={Normal:R} R={Radial:R}";
    }
}
