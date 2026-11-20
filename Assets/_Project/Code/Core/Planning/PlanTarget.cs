using System;
using Spatium.Core.Bodies;

namespace Spatium.Core.Planning
{
    /// <summary>
    /// A vehicle's target (UX §2), an immutable value saved per vehicle (<c>VehicleState.Target</c>: a save needs
    /// <see cref="Kind"/> and <see cref="Body"/>).
    /// </summary>
    public readonly struct PlanTarget : IEquatable<PlanTarget>
    {
        public PlanTarget(TargetKind kind, BodyId body)
        {
            Kind = kind;
            Body = body;
        }

        /// <summary>No target.</summary>
        public static PlanTarget None => default;

        /// <summary>Targets <paramref name="body"/>.</summary>
        public static PlanTarget ForBody(BodyId body) => new PlanTarget(TargetKind.Body, body);

        public TargetKind Kind { get; }

        /// <summary>The target body (<see cref="TargetKind.Body"/>); <see cref="BodyId.None"/> otherwise.</summary>
        public BodyId Body { get; }

        /// <summary>True for no target.</summary>
        public bool IsNone => Kind == TargetKind.None;

        public bool Equals(PlanTarget other) => Kind == other.Kind && Body == other.Body;
        public override bool Equals(object obj) => obj is PlanTarget other && Equals(other);
        public override int GetHashCode() => HashCode.Combine((int)Kind, Body);
        public static bool operator ==(PlanTarget a, PlanTarget b) => a.Equals(b);
        public static bool operator !=(PlanTarget a, PlanTarget b) => !a.Equals(b);
        public override string ToString() => IsNone ? "<no target>" : $"{Kind} {Body}";
    }
}
