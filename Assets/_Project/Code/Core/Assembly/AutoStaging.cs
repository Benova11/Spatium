using System.Collections.Generic;

namespace Spatium.Core.Assembly
{
    /// <summary>The reference <see cref="IAutoStaging"/> (the rule is stated there).</summary>
    public sealed class AutoStaging : IAutoStaging
    {
        readonly IStagingTopologyBuilder _topology;
        readonly IPayloadHardware _payload;

        public AutoStaging(IStagingTopologyBuilder topology, IPayloadHardware payload)
        {
            _topology = topology;
            _payload = payload;
        }

        public int ProposeAscentStageLimit(VehicleDesign design, IReadOnlyList<DesignStage> stages)
        {
            StagingTopology topology = _topology.Build(design);
            var payloadSegments = new HashSet<int>();
            int deepest = -1;
            for (int i = 0; i < topology.Parts.Count; i++)
            {
                int id = topology.Parts[i];
                if (design.TryGetPart(id, out DesignPart part) && _payload.IsPayload(part.PartId) && topology.Segment.TryGetValue(id, out int segment))
                {
                    payloadSegments.Add(segment);
                    deepest = System.Math.Max(deepest, topology.Depth.TryGetValue(id, out int depth) ? depth : 0);
                }
            }

            if (payloadSegments.Count == 0)
            {
                return Vehicles.VehicleBlueprint.AllStages;
            }

            int marker = Vehicles.VehicleBlueprint.NoAscentStages;
            for (int s = 0; s < stages.Count; s++)
            {
                IReadOnlyList<int> ids = stages[s].PartInstanceIds;
                for (int k = 0; k < ids.Count; k++)
                {
                    StageAction action = topology.ActionOf(ids[k]);
                    // Ascent hardware lies below the payload: deeper (from the command part) than its deepest piece, off its segments.
                    if ((action == StageAction.Ignite || action == StageAction.Release) && topology.Segment.TryGetValue(ids[k], out int segment)
                        && !payloadSegments.Contains(segment) && topology.Depth.TryGetValue(ids[k], out int partDepth) && partDepth > deepest)
                    {
                        marker = s;
                    }
                }
            }

            return marker;
        }

        public IReadOnlyList<DesignStage> Build(VehicleDesign design)
        {
            StagingTopology topology = _topology.Build(design);
            var stages = new List<DesignStage>();
            if (topology.Parts.Count == 0)
            {
                return stages;
            }

            var lit = new HashSet<int>();

            // 1. Lift-off: engines of every segment with no stack separation beyond it.
            var liftOff = new List<int>();
            for (int i = 0; i < topology.Parts.Count; i++)
            {
                int id = topology.Parts[i];
                if (topology.ActionOf(id) == StageAction.Ignite && !HasStackSeparationBeyond(topology, topology.Segment[id]))
                {
                    liftOff.Add(id);
                    lit.Add(id);
                }
            }

            Add(stages, liftOff);

            // 2. Clamps.
            Add(stages, topology.PartsWith(StageAction.Release));

            // 3. Separations deepest first, each followed by the ignition of the segment it leaves at the bottom;
            // 4. jettisons right after the first stack separation's activations.
            List<List<StagingCut>> jettisons = Sets(design, topology, StageAction.Jettison);
            bool jettisoned = false;
            List<List<StagingCut>> separations = Sets(design, topology, StageAction.Separate);
            for (int s = 0; s < separations.Count; s++)
            {
                List<StagingCut> set = separations[s];
                Add(stages, FiringParts(set));
                var ignite = new List<int>();
                bool stack = false;
                for (int c = 0; c < set.Count; c++)
                {
                    stack |= !set[c].IsRadial;
                    List<int> engines = topology.EnginesIn(set[c].NearSegment);
                    for (int e = 0; e < engines.Count; e++)
                    {
                        if (lit.Add(engines[e]))
                        {
                            ignite.Add(engines[e]);
                        }
                    }
                }

                ignite.Sort();
                Add(stages, ignite);
                if (stack && !jettisoned)
                {
                    AddEach(stages, jettisons);
                    jettisoned = true;
                }
            }

            if (!jettisoned)
            {
                AddEach(stages, jettisons);
            }

            // 5. Parachutes last.
            Add(stages, topology.PartsWith(StageAction.Deploy));
            return stages;
        }

        static bool HasStackSeparationBeyond(StagingTopology topology, int segment)
        {
            for (int c = 0; c < topology.Cuts.Count; c++)
            {
                StagingCut cut = topology.Cuts[c];
                if (cut.NearSegment == segment && cut.Action == StageAction.Separate && !cut.IsRadial)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>The cuts with <paramref name="action"/> grouped by symmetry set of their firing parts, deepest first (then by lowest id).</summary>
        static List<List<StagingCut>> Sets(VehicleDesign design, StagingTopology topology, StageAction action)
        {
            var sets = new List<List<StagingCut>>();
            var keys = new List<int>();
            for (int c = 0; c < topology.Cuts.Count; c++)
            {
                StagingCut cut = topology.Cuts[c];
                if (cut.Action != action)
                {
                    continue;
                }

                design.TryGetPart(cut.PartInstanceId, out DesignPart part);
                // Group key: the symmetry group (negative so it never collides with an instance id), else the part itself.
                int key = part.SymmetryGroup != 0 ? -part.SymmetryGroup : cut.PartInstanceId;
                int index = keys.IndexOf(key);
                if (index < 0)
                {
                    keys.Add(key);
                    sets.Add(new List<StagingCut>());
                    index = sets.Count - 1;
                }

                sets[index].Add(cut);
            }

            sets.Sort((a, b) =>
            {
                int depth = MaxDepth(b).CompareTo(MaxDepth(a));
                return depth != 0 ? depth : MinId(a).CompareTo(MinId(b));
            });
            return sets;
        }

        static int MaxDepth(List<StagingCut> set)
        {
            int depth = 0;
            for (int i = 0; i < set.Count; i++)
            {
                depth = System.Math.Max(depth, set[i].Depth);
            }

            return depth;
        }

        static int MinId(List<StagingCut> set)
        {
            int id = int.MaxValue;
            for (int i = 0; i < set.Count; i++)
            {
                id = System.Math.Min(id, set[i].PartInstanceId);
            }

            return id;
        }

        static List<int> FiringParts(List<StagingCut> set)
        {
            var parts = new List<int>();
            for (int i = 0; i < set.Count; i++)
            {
                if (!parts.Contains(set[i].PartInstanceId))
                {
                    parts.Add(set[i].PartInstanceId);
                }
            }

            parts.Sort();
            return parts;
        }

        static void AddEach(List<DesignStage> stages, List<List<StagingCut>> sets)
        {
            for (int s = 0; s < sets.Count; s++)
            {
                Add(stages, FiringParts(sets[s]));
            }
        }

        static void Add(List<DesignStage> stages, List<int> parts)
        {
            if (parts.Count > 0)
            {
                stages.Add(new DesignStage(parts, StageCondition.Auto));
            }
        }
    }
}
