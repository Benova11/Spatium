using System;
using System.Collections.Generic;

namespace Spatium.Core.Assembly
{
    /// <summary>The checklist's verdict: blockers first, then cautions, then advisories (each group in id order).</summary>
    public sealed class DesignChecklist
    {
        public DesignChecklist(IReadOnlyList<ChecklistItem> items)
        {
            Items = items ?? Array.Empty<ChecklistItem>();
            for (int i = 0; i < Items.Count; i++)
            {
                switch (Items[i].Severity)
                {
                    case CheckSeverity.Blocker: BlockerCount++; break;
                    case CheckSeverity.Caution: CautionCount++; break;
                    default: AdvisoryCount++; break;
                }
            }
        }

        public IReadOnlyList<ChecklistItem> Items { get; }
        public int BlockerCount { get; }
        public int CautionCount { get; }
        public int AdvisoryCount { get; }
        /// <summary>True when nothing blocks Launch.</summary>
        public bool CanLaunch => BlockerCount == 0;

        /// <summary>The first item with <paramref name="id"/>, or null.</summary>
        public ChecklistItem Find(ChecklistItemId id)
        {
            for (int i = 0; i < Items.Count; i++)
            {
                if (Items[i].Id == id)
                {
                    return Items[i];
                }
            }

            return null;
        }
    }
}
