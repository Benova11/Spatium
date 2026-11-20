using System.Collections.Generic;

namespace Spatium.Core.Assembly
{
    /// <summary>
    /// Which stage of one stage list is which stage of another (stage identity across a renumbering — auto-staging inserting or
    /// removing a stage): a stage is the stage whose part set it overlaps most. One home for re-staging (carrying player-set
    /// conditions) and the ghost preview (the affected stage before and after).
    /// </summary>
    public static class StageCorrespondence
    {
        /// <summary>
        /// For each stage of <paramref name="to"/>, the index of the stage of <paramref name="from"/> sharing the most part
        /// instances with it (ties: the one with fewer parts the two do not share, then the lower index); −1 when it shares
        /// none. Several stages may map to the same one (a stage that split).
        /// </summary>
        public static int[] Match(IReadOnlyList<DesignStage> from, IReadOnlyList<DesignStage> to)
        {
            var matches = new int[to.Count];
            var sets = new HashSet<int>[from.Count];
            for (int f = 0; f < from.Count; f++)
            {
                sets[f] = new HashSet<int>(from[f].PartInstanceIds);
            }

            for (int t = 0; t < to.Count; t++)
            {
                matches[t] = -1;
                int bestShared = 0, bestOther = int.MaxValue;
                IReadOnlyList<int> ids = to[t].PartInstanceIds;
                for (int f = 0; f < from.Count; f++)
                {
                    int shared = 0;
                    for (int k = 0; k < ids.Count; k++)
                    {
                        if (sets[f].Contains(ids[k]))
                        {
                            shared++;
                        }
                    }

                    int other = ids.Count + sets[f].Count - 2 * shared;
                    if (shared > 0 && (shared > bestShared || (shared == bestShared && other < bestOther)))
                    {
                        matches[t] = f;
                        bestShared = shared;
                        bestOther = other;
                    }
                }
            }

            return matches;
        }
    }
}
