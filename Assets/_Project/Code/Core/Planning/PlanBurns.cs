using System.Collections.Generic;
using Spatium.Core.Prediction;

namespace Spatium.Core.Planning
{
    /// <summary>Plan-level burn bookkeeping shared by the warp schedule and the next-event query (pure helpers).</summary>
    internal static class PlanBurns
    {
        /// <summary>The Δv of the plan's future nodes before node <paramref name="index"/> (missed nodes spend nothing), m/s.</summary>
        public static double DeltaVBefore(IReadOnlyList<ManoeuvreNode> nodes, int index, double now)
        {
            double sum = 0.0;
            for (int i = 0; i < index && i < nodes.Count; i++)
            {
                if (nodes[i].Time >= now)
                {
                    sum += nodes[i].DeltaVMagnitude;
                }
            }

            return sum;
        }
    }
}
