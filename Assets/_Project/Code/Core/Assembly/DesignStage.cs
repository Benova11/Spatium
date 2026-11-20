using System;
using System.Collections.Generic;

namespace Spatium.Core.Assembly
{
    /// <summary>One activation of a design's stage list (immutable): the part instances it fires and its read-out condition.</summary>
    public sealed class DesignStage : IEquatable<DesignStage>
    {
        public DesignStage(IReadOnlyList<int> partInstanceIds, StageCondition condition)
        {
            PartInstanceIds = partInstanceIds ?? Array.Empty<int>();
            Condition = condition;
        }

        /// <summary>The part instances this activation fires, in order.</summary>
        public IReadOnlyList<int> PartInstanceIds { get; }
        /// <summary>The condition its read-outs are given under (UX conditions chip).</summary>
        public StageCondition Condition { get; }

        /// <summary>True if the activation fires <paramref name="instanceId"/>.</summary>
        public bool Contains(int instanceId)
        {
            for (int i = 0; i < PartInstanceIds.Count; i++)
            {
                if (PartInstanceIds[i] == instanceId)
                {
                    return true;
                }
            }

            return false;
        }

        public DesignStage WithCondition(StageCondition condition) => new DesignStage(PartInstanceIds, condition);

        public bool Equals(DesignStage other)
        {
            if (other == null || !Condition.Equals(other.Condition) || PartInstanceIds.Count != other.PartInstanceIds.Count)
            {
                return false;
            }

            for (int i = 0; i < PartInstanceIds.Count; i++)
            {
                if (PartInstanceIds[i] != other.PartInstanceIds[i])
                {
                    return false;
                }
            }

            return true;
        }

        public override bool Equals(object obj) => obj is DesignStage other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(PartInstanceIds.Count, Condition);
    }
}
