using System.Collections.Generic;

namespace Spatium.Core.Assembly
{
    /// <summary>The reference <see cref="IStagingOperations"/>.</summary>
    public sealed class StagingOperations : IStagingOperations
    {
        readonly IAutoStaging _autoStaging;
        readonly IStageActionTable _actions;

        public StagingOperations(IAutoStaging autoStaging, IStageActionTable actions)
        {
            _autoStaging = autoStaging;
            _actions = actions;
        }

        public VehicleDesign Normalise(VehicleDesign design)
        {
            var stages = new List<DesignStage>();
            if (design.AutoStaging)
            {
                // A player-set condition stays with its stage, found by its parts, not its index (an inserted or removed
                // auto stage renumbers the rest).
                IReadOnlyList<DesignStage> built = _autoStaging.Build(design);
                int[] previous = StageCorrespondence.Match(design.Stages, built);
                for (int s = 0; s < built.Count; s++)
                {
                    stages.Add(previous[s] >= 0 ? built[s].WithCondition(design.Stages[previous[s]].Condition) : built[s]);
                }

                // Auto-staging proposes the payload marker while the design has none of its own (S4 T4).
                VehicleDesign staged = design.WithStages(stages, true);
                return staged.AscentStageLimit == Vehicles.VehicleBlueprint.AllStages
                    ? staged.WithAscentStageLimit(_autoStaging.ProposeAscentStageLimit(staged, stages))
                    : staged;
            }

            for (int s = 0; s < design.Stages.Count; s++)
            {
                var ids = new List<int>();
                IReadOnlyList<int> stage = design.Stages[s].PartInstanceIds;
                for (int k = 0; k < stage.Count; k++)
                {
                    if (design.Contains(stage[k]) && !ids.Contains(stage[k]))
                    {
                        ids.Add(stage[k]);
                    }
                }

                if (ids.Count > 0)
                {
                    stages.Add(new DesignStage(ids, design.Stages[s].Condition));
                }
            }

            return design.WithStages(stages, false);
        }

        public DesignEdit MoveToStage(VehicleDesign design, int instanceId, int stageIndex, EditScope scope)
        {
            if (!Stageable(design, instanceId, scope, out List<int> set, out EditResult refusal))
            {
                return new DesignEdit(design, refusal);
            }

            if (stageIndex < 0 || stageIndex >= design.Stages.Count)
            {
                return Refused(design, EditRefusal.InvalidStage);
            }

            List<List<int>> lists = Without(design, set);
            lists[stageIndex].AddRange(set);
            return Applied(design, lists, set);
        }

        public DesignEdit MoveToNewStage(VehicleDesign design, int instanceId, int insertAt, EditScope scope)
        {
            if (!Stageable(design, instanceId, scope, out List<int> set, out EditResult refusal))
            {
                return new DesignEdit(design, refusal);
            }

            if (insertAt < 0 || insertAt > design.Stages.Count)
            {
                return Refused(design, EditRefusal.InvalidStage);
            }

            List<List<int>> lists = Without(design, set);
            lists.Insert(insertAt, new List<int>(set));
            return Applied(design, lists, set, insertAt);
        }

        public DesignEdit Unstage(VehicleDesign design, int instanceId, EditScope scope)
        {
            if (!Stageable(design, instanceId, scope, out List<int> set, out EditResult refusal))
            {
                return new DesignEdit(design, refusal);
            }

            bool staged = false;
            for (int i = 0; i < set.Count; i++)
            {
                staged |= design.StageOf(set[i]) >= 0;
            }

            return staged ? Applied(design, Without(design, set), set) : Refused(design, EditRefusal.NoChange);
        }

        public DesignEdit MoveStage(VehicleDesign design, int from, int to)
        {
            if (from < 0 || from >= design.Stages.Count || to < 0 || to >= design.Stages.Count)
            {
                return Refused(design, EditRefusal.InvalidStage);
            }

            if (from == to)
            {
                return Refused(design, EditRefusal.NoChange);
            }

            var stages = new List<DesignStage>(design.Stages);
            DesignStage moved = stages[from];
            stages.RemoveAt(from);
            stages.Insert(to, moved);
            return new DesignEdit(Normalise(design.WithStages(stages, false)), EditResult.Applied(null));
        }

        public DesignEdit AddStage(VehicleDesign design, int insertAt)
        {
            if (insertAt < 0 || insertAt > design.Stages.Count)
            {
                return Refused(design, EditRefusal.InvalidStage);
            }

            var stages = new List<DesignStage>(design.Stages);
            stages.Insert(insertAt, new DesignStage(new int[0], StageCondition.Auto));
            // Not normalised: the empty stage stays until the next edit leaves it empty.
            return new DesignEdit(design.WithStages(stages, false), EditResult.Applied(null));
        }

        public DesignEdit RemoveStage(VehicleDesign design, int stageIndex)
        {
            if (stageIndex < 0 || stageIndex >= design.Stages.Count)
            {
                return Refused(design, EditRefusal.InvalidStage);
            }

            var stages = new List<DesignStage>(design.Stages);
            stages.RemoveAt(stageIndex);
            return new DesignEdit(Normalise(design.WithStages(stages, false)), EditResult.Applied(null));
        }

        public DesignEdit SetStageCondition(VehicleDesign design, int stageIndex, StageCondition condition)
        {
            if (stageIndex < 0 || stageIndex >= design.Stages.Count)
            {
                return Refused(design, EditRefusal.InvalidStage);
            }

            if (design.Stages[stageIndex].Condition.Equals(condition))
            {
                return Refused(design, EditRefusal.NoChange);
            }

            var stages = new List<DesignStage>(design.Stages);
            stages[stageIndex] = stages[stageIndex].WithCondition(condition);
            return new DesignEdit(design.WithStages(stages, design.AutoStaging), EditResult.Applied(null));
        }

        public DesignEdit SetAllStageConditions(VehicleDesign design, StageCondition condition)
        {
            var stages = new List<DesignStage>(design.Stages.Count);
            bool changed = false;
            for (int s = 0; s < design.Stages.Count; s++)
            {
                changed |= !design.Stages[s].Condition.Equals(condition);
                stages.Add(design.Stages[s].WithCondition(condition));
            }

            return changed ? new DesignEdit(design.WithStages(stages, design.AutoStaging), EditResult.Applied(null)) : Refused(design, EditRefusal.NoChange);
        }

        public DesignEdit ResetToAuto(VehicleDesign design)
        {
            VehicleDesign rebuilt = Normalise(design.WithStages(design.Stages, true));
            return rebuilt.Equals(design) ? Refused(design, EditRefusal.NoChange) : new DesignEdit(rebuilt, EditResult.Applied(null));
        }

        /// <summary>The connected, activatable parts of <paramref name="instanceId"/>'s scope.</summary>
        bool Stageable(VehicleDesign design, int instanceId, EditScope scope, out List<int> set, out EditResult refusal)
        {
            set = new List<int>();
            refusal = default;
            if (!design.Contains(instanceId))
            {
                refusal = EditResult.Refused(EditRefusal.UnknownInstance);
                return false;
            }

            if (!design.IsConnected(instanceId) || _actions.ActionOf(design, instanceId) == StageAction.None)
            {
                refusal = EditResult.Refused(EditRefusal.NotStageable);
                return false;
            }

            IReadOnlyList<int> members = scope == EditScope.SymmetrySet ? design.SymmetrySet(instanceId) : new[] { instanceId };
            for (int i = 0; i < members.Count; i++)
            {
                if (design.IsConnected(members[i]) && _actions.ActionOf(design, members[i]) != StageAction.None)
                {
                    set.Add(members[i]);
                }
            }

            return true;
        }

        static List<List<int>> Without(VehicleDesign design, List<int> set)
        {
            var lists = new List<List<int>>(design.Stages.Count);
            for (int s = 0; s < design.Stages.Count; s++)
            {
                var ids = new List<int>();
                IReadOnlyList<int> stage = design.Stages[s].PartInstanceIds;
                for (int k = 0; k < stage.Count; k++)
                {
                    if (!set.Contains(stage[k]))
                    {
                        ids.Add(stage[k]);
                    }
                }

                lists.Add(ids);
            }

            return lists;
        }

        DesignEdit Applied(VehicleDesign design, List<List<int>> lists, List<int> affected, int insertedAt = -1)
        {
            var stages = new List<DesignStage>(lists.Count);
            for (int s = 0, old = 0; s < lists.Count; s++)
            {
                bool inserted = s == insertedAt;
                StageCondition condition = inserted || old >= design.Stages.Count ? StageCondition.Auto : design.Stages[old].Condition;
                stages.Add(new DesignStage(lists[s], condition));
                if (!inserted)
                {
                    old++;
                }
            }

            return new DesignEdit(Normalise(design.WithStages(stages, false)), EditResult.Applied(affected));
        }

        static DesignEdit Refused(VehicleDesign design, EditRefusal reason) => new DesignEdit(design, EditResult.Refused(reason));
    }
}
