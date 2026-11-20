using System;
using System.Collections.Generic;

namespace Spatium.Core.Assembly
{
    /// <summary>One chip of a stage row: the parts of one definition doing one action (<c>ign BOOSTER ×9</c>).</summary>
    public readonly struct StageItem
    {
        public StageItem(StageAction action, string partId, IReadOnlyList<int> partInstanceIds)
        {
            Action = action;
            PartId = partId;
            PartInstanceIds = partInstanceIds ?? Array.Empty<int>();
        }

        public StageAction Action { get; }
        /// <summary>The parts' definition id (the UI takes the label from the definition).</summary>
        public string PartId { get; }
        public IReadOnlyList<int> PartInstanceIds { get; }
        /// <summary>The chip's <c>×n</c>.</summary>
        public int Count => PartInstanceIds.Count;
    }
}
