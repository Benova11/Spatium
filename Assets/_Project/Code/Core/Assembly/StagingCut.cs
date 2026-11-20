using System.Collections.Generic;

namespace Spatium.Core.Assembly
{
    /// <summary>
    /// One connection a decoupler or fairing cuts when it fires (<see cref="StagingTopology"/>): the firing part, the
    /// neighbour across the cut, the segments either side (far = away from the command part) and every part on the far side.
    /// </summary>
    public sealed class StagingCut
    {
        public StagingCut(int partInstanceId, int neighbourInstanceId, int nearSegment, int farSegment, bool isRadial, StageAction action,
            int depth, IReadOnlyCollection<int> farParts)
        {
            PartInstanceId = partInstanceId;
            NeighbourInstanceId = neighbourInstanceId;
            NearSegment = nearSegment;
            FarSegment = farSegment;
            IsRadial = isRadial;
            Action = action;
            Depth = depth;
            FarParts = farParts;
        }

        /// <summary>The decoupler or fairing that fires.</summary>
        public int PartInstanceId { get; }
        public int NeighbourInstanceId { get; }
        /// <summary>The segment that stays (toward the command part).</summary>
        public int NearSegment { get; }
        /// <summary>The segment that leaves.</summary>
        public int FarSegment { get; }
        /// <summary>The cut is through a radial attachment (a strap-on), not along the stack.</summary>
        public bool IsRadial { get; }
        /// <summary><see cref="StageAction.Separate"/> or <see cref="StageAction.Jettison"/>.</summary>
        public StageAction Action { get; }
        /// <summary>The firing part's tree distance from the command part.</summary>
        public int Depth { get; }
        /// <summary>Every part that leaves with the far side.</summary>
        public IReadOnlyCollection<int> FarParts { get; }
    }
}
