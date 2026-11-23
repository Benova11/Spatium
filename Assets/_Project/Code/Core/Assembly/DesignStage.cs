using System;
using System.Collections.Generic;

namespace Spatium.Core.Assembly
{
    /// <summary>One activation of a design's stage list (immutable): the part instances it fires, its read-out condition and its role label.</summary>
    public sealed class DesignStage : IEquatable<DesignStage>
    {
        public DesignStage(IReadOnlyList<int> partInstanceIds, StageCondition condition, string role = null)
        {
            PartInstanceIds = partInstanceIds ?? Array.Empty<int>();
            Condition = condition;
            Role = string.IsNullOrWhiteSpace(role) ? null : role.Trim().ToUpperInvariant();
        }

        /// <summary>The part instances this activation fires, in order.</summary>
        public IReadOnlyList<int> PartInstanceIds { get; }
        /// <summary>The condition its read-outs are given under (UX conditions chip).</summary>
        public StageCondition Condition { get; }
        /// <summary>The authored role label (<c>DESCENT</c> …, UX return-and-entry §6.3), or null for the default derived from the parts.</summary>
        public string Role { get; }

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

        public DesignStage WithCondition(StageCondition condition) => new DesignStage(PartInstanceIds, condition, Role);

        public bool Equals(DesignStage other)
        {
            if (other == null || !Condition.Equals(other.Condition) || Role != other.Role || PartInstanceIds.Count != other.PartInstanceIds.Count)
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
