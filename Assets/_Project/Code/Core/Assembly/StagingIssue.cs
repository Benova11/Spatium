using System;
using System.Collections.Generic;

namespace Spatium.Core.Assembly
{
    /// <summary>
    /// One staging mistake found by <see cref="IStagingChecks"/>: its stable id, severity, the stages it names (indices,
    /// S1 = 0; −1 when not applicable) and the parts concerned. The UI words it (<c>S2 ignites BOOSTER ×1 below …</c>).
    /// </summary>
    public readonly struct StagingIssue
    {
        public StagingIssue(StagingCheckId id, CheckSeverity severity, int stageIndex, int otherStageIndex, IReadOnlyList<int> partInstanceIds)
        {
            Id = id;
            Severity = severity;
            StageIndex = stageIndex;
            OtherStageIndex = otherStageIndex;
            PartInstanceIds = partInstanceIds ?? Array.Empty<int>();
        }

        public StagingCheckId Id { get; }
        public CheckSeverity Severity { get; }
        /// <summary>The stage the issue is about (see <see cref="StagingCheckId"/>); −1 for unstaged parts.</summary>
        public int StageIndex { get; }
        /// <summary>The other stage it is measured against; −1 when none.</summary>
        public int OtherStageIndex { get; }
        /// <summary>The parts concerned (the engine(s), chutes, fairing, unstaged parts…).</summary>
        public IReadOnlyList<int> PartInstanceIds { get; }
    }
}
