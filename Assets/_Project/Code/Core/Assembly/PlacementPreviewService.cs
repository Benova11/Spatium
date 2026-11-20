using System.Collections.Generic;

namespace Spatium.Core.Assembly
{
    /// <summary>
    /// The reference <see cref="IPlacementPreview"/>: the same <see cref="IDesignOperations.AddPart"/> the click would run, on
    /// a copy, and the stage figures before and after (<see cref="IDesignStagePerformance"/>). The affected stage is the new
    /// part's own stage when it is a propulsive one (a new engine), else the propulsive stage whose own wet mass grew most.
    /// </summary>
    public sealed class PlacementPreviewService : IPlacementPreview
    {
        readonly IDesignOperations _operations;
        readonly IDesignStagePerformance _performance;
        readonly IAttachmentRules _rules;

        public PlacementPreviewService(IDesignOperations operations, IDesignStagePerformance performance, IAttachmentRules rules)
        {
            _operations = operations;
            _performance = performance;
            _rules = rules;
        }

        public PlacementPreview Preview(VehicleDesign design, string partId, string ownNodeId, AttachTarget target, int symmetry)
        {
            DesignEdit edit = _operations.AddPart(design, partId, ownNodeId, target, symmetry);
            if (!edit.Result.IsApplied)
            {
                return new PlacementPreview(edit.Result.Check, 0, -1, 0, 0, 0, 0, 0, 0);
            }

            StagePerformance before = _performance.Evaluate(design);
            StagePerformance after = _performance.Evaluate(edit.Design);
            int affected = Affected(edit.Design, edit.Result.AffectedInstanceIds, before, after);
            StageReadout old = affected >= 0 && affected < before.Stages.Count ? before.Stages[affected] : null;
            StageReadout now = affected >= 0 ? after.Stages[affected] : null;
            return new PlacementPreview(_rules.CheckPart(design, partId, ownNodeId, target), after.MassWet - before.MassWet, affected,
                old?.DeltaV ?? 0, now?.DeltaV ?? 0, old?.TwrIgnition ?? 0, now?.TwrIgnition ?? 0,
                before.DeltaVAsConfigured, after.DeltaVAsConfigured);
        }

        static int Affected(VehicleDesign design, IReadOnlyList<int> created, StagePerformance before, StagePerformance after)
        {
            for (int i = 0; i < created.Count; i++)
            {
                int stage = design.StageOf(created[i]);
                if (stage >= 0 && stage < after.Stages.Count && after.Stages[stage].IsPropulsive)
                {
                    return stage;
                }
            }

            int best = -1;
            double growth = 0;
            for (int s = 0; s < after.Stages.Count; s++)
            {
                if (!after.Stages[s].IsPropulsive)
                {
                    continue;
                }

                double previous = s < before.Stages.Count ? before.Stages[s].StageWetMass : 0;
                double delta = after.Stages[s].StageWetMass - previous;
                if (best < 0 || delta > growth)
                {
                    best = s;
                    growth = delta;
                }
            }

            return best;
        }
    }
}
