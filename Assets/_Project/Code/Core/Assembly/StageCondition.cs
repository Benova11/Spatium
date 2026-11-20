using System;
using Spatium.Core.Bodies;

namespace Spatium.Core.Assembly
{
    /// <summary>
    /// The condition a stage's Δv and TWR are read under (the UX's conditions chip): <see cref="Auto"/>, a body's surface
    /// or vacuum, each with that body's surface gravity for TWR. Resolved to numbers by <see cref="IStageConditionResolver"/>.
    /// </summary>
    public readonly struct StageCondition : IEquatable<StageCondition>
    {
        public StageCondition(StageConditionKind kind, BodyId body)
        {
            Kind = kind;
            Body = body;
        }

        /// <summary>The automatic condition (UX: <c>Earth SL</c> for stages fired on the pad, <c>vac</c> otherwise).</summary>
        public static StageCondition Auto => new StageCondition(StageConditionKind.Auto, BodyId.None);

        /// <summary>At <paramref name="body"/>'s surface.</summary>
        public static StageCondition Surface(BodyId body) => new StageCondition(StageConditionKind.Surface, body);

        /// <summary>In vacuum, with <paramref name="body"/>'s surface gravity for TWR.</summary>
        public static StageCondition Vacuum(BodyId body) => new StageCondition(StageConditionKind.Vacuum, body);

        public StageConditionKind Kind { get; }
        /// <summary>The body whose pressure and gravity apply (<see cref="BodyId.None"/> for <see cref="StageConditionKind.Auto"/>).</summary>
        public BodyId Body { get; }

        public bool Equals(StageCondition other) => Kind == other.Kind && Body.Equals(other.Body);

        public override bool Equals(object obj) => obj is StageCondition other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(Kind, Body);
    }
}
