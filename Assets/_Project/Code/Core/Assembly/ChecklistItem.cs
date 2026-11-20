using System;
using System.Collections.Generic;

namespace Spatium.Core.Assembly
{
    /// <summary>
    /// One line of the validity checklist (UX §9 <c>checks[]</c>): stable id, severity, the numbers involved and the parts
    /// concerned (a click frames them). Staging mistakes come through as <see cref="ChecklistItemId.StagingIssue"/> with
    /// their <see cref="StagingCheck"/> and stages.
    /// </summary>
    public sealed class ChecklistItem
    {
        public ChecklistItem(ChecklistItemId id, CheckSeverity severity, IReadOnlyList<CheckValue> values, IReadOnlyList<int> partInstanceIds, StagingIssue staging = default)
        {
            Id = id;
            Severity = severity;
            Values = values ?? Array.Empty<CheckValue>();
            PartInstanceIds = partInstanceIds ?? Array.Empty<int>();
            Staging = staging;
        }

        public ChecklistItemId Id { get; }
        public CheckSeverity Severity { get; }
        public IReadOnlyList<CheckValue> Values { get; }
        public IReadOnlyList<int> PartInstanceIds { get; }
        /// <summary>For <see cref="ChecklistItemId.StagingIssue"/>: the staging issue (default otherwise).</summary>
        public StagingIssue Staging { get; }
        /// <summary>For <see cref="ChecklistItemId.StagingIssue"/>: which staging check.</summary>
        public StagingCheckId StagingCheck => Staging.Id;

        /// <summary>The value under <paramref name="key"/>; NaN when the item has none.</summary>
        public double ValueOf(string key)
        {
            for (int i = 0; i < Values.Count; i++)
            {
                if (Values[i].Key == key)
                {
                    return Values[i].Value;
                }
            }

            return double.NaN;
        }
    }
}
