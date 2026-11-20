using System;
using System.Collections.Generic;

namespace Spatium.Core.Assembly
{
    /// <summary>
    /// A design's vehicle as staging sees it (built by <see cref="IStagingTopologyBuilder"/>; connected parts only): the
    /// command part, each part's depth from it, the segments (parts joined without a decoupler or fairing between them),
    /// the cuts, and each part's stage action. Plain data.
    /// </summary>
    public sealed class StagingTopology
    {
        public StagingTopology(IReadOnlyList<int> parts, int commandPart, IReadOnlyDictionary<int, int> depth, IReadOnlyDictionary<int, int> segment,
            int segmentCount, IReadOnlyList<StagingCut> cuts, IReadOnlyDictionary<int, StageAction> actions)
        {
            Parts = parts ?? Array.Empty<int>();
            CommandPart = commandPart;
            Depth = depth;
            Segment = segment;
            SegmentCount = segmentCount;
            Cuts = cuts ?? Array.Empty<StagingCut>();
            Actions = actions;
        }

        /// <summary>The connected parts, by instance id.</summary>
        public IReadOnlyList<int> Parts { get; }
        /// <summary>The command part (highest control priority, lowest id on a tie; the root when there is none); −1 when empty.</summary>
        public int CommandPart { get; }
        /// <summary>Tree distance of each part from <see cref="CommandPart"/>.</summary>
        public IReadOnlyDictionary<int, int> Depth { get; }
        /// <summary>Each part's segment index (the command part's segment is 0).</summary>
        public IReadOnlyDictionary<int, int> Segment { get; }
        public int SegmentCount { get; }
        /// <summary>Every cut, in part order of the firing parts.</summary>
        public IReadOnlyList<StagingCut> Cuts { get; }
        /// <summary>Each part's stage action (<see cref="StageAction.None"/> when not activatable).</summary>
        public IReadOnlyDictionary<int, StageAction> Actions { get; }

        /// <summary>The part's action.</summary>
        public StageAction ActionOf(int instanceId) => Actions.TryGetValue(instanceId, out StageAction action) ? action : StageAction.None;

        /// <summary>The parts with <paramref name="action"/>, by instance id.</summary>
        public List<int> PartsWith(StageAction action)
        {
            var list = new List<int>();
            for (int i = 0; i < Parts.Count; i++)
            {
                if (ActionOf(Parts[i]) == action)
                {
                    list.Add(Parts[i]);
                }
            }

            return list;
        }

        /// <summary>The engines (ignite action) in <paramref name="segment"/>, by instance id.</summary>
        public List<int> EnginesIn(int segment)
        {
            var list = new List<int>();
            for (int i = 0; i < Parts.Count; i++)
            {
                if (Segment[Parts[i]] == segment && ActionOf(Parts[i]) == StageAction.Ignite)
                {
                    list.Add(Parts[i]);
                }
            }

            return list;
        }
    }
}
