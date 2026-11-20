using System;
using System.Collections.Generic;

namespace Spatium.Core.Assembly
{
    /// <summary>
    /// What an editor operation did: applied (one undo step) or refused with a reason. For attach refusals
    /// <see cref="Check"/> carries the numbers (diameters, kinds). <see cref="AffectedInstanceIds"/> lists the parts created
    /// (add, duplicate) or touched (delete: the removed ones).
    /// </summary>
    public readonly struct EditResult
    {
        public EditResult(EditRefusal refusal, AttachCheck check, IReadOnlyList<int> affectedInstanceIds)
        {
            Refusal = refusal;
            Check = check;
            AffectedInstanceIds = affectedInstanceIds ?? Array.Empty<int>();
        }

        public static EditResult Applied(IReadOnlyList<int> affected) => new EditResult(EditRefusal.None, default, affected);

        public static EditResult Refused(EditRefusal reason) => new EditResult(reason, default, null);

        public static EditResult Refused(EditRefusal reason, AttachCheck check) => new EditResult(reason, check, null);

        /// <summary>True when the design changed.</summary>
        public bool IsApplied => Refusal == EditRefusal.None;
        public EditRefusal Refusal { get; }
        /// <summary>The attachment verdict behind an attach refusal (default otherwise).</summary>
        public AttachCheck Check { get; }
        /// <summary>Instances created or removed by the operation, in order.</summary>
        public IReadOnlyList<int> AffectedInstanceIds { get; }
    }
}
