using System.Collections.Generic;

namespace Spatium.Core.Assembly
{
    /// <summary>
    /// The reference <see cref="IPlacementPreview"/>: the same <see cref="IDesignOperations.Place"/> the click runs, on a copy,
    /// and the stage figures before and after (<see cref="IDesignStagePerformance"/>). The affected stage is the new part's own
    /// stage when it is a propulsive one (a new engine), else the propulsive stage whose own wet mass grew most. Stages before
    /// and after are matched by their parts (<see cref="StageCorrespondence"/>), not by index, as auto-staging may renumber them.
    /// The "before" figures are kept for the design they were evaluated on (designs are immutable values): a ghost moving over one
    /// design evaluates it once, not once per node it passes.
    /// </summary>
    public sealed class PlacementPreviewService : IPlacementPreview
    {
        readonly IDesignOperations _operations;
        readonly IDesignStagePerformance _performance;
        VehicleDesign _beforeDesign;
        StagePerformance _before;

        public PlacementPreviewService(IDesignOperations operations, IDesignStagePerformance performance)
        {
            _operations = operations;
            _performance = performance;
        }

        public PlacementPreview Preview(VehicleDesign design, DesignPlacement placement)
        {
            DesignEdit edit = _operations.Place(design, placement);
            if (!edit.Result.IsApplied)
            {
                return new PlacementPreview(edit.Result.Check, 0, -1, 0, 0, 0, 0, 0, 0);
            }

            StagePerformance before = Before(design);
            StagePerformance after = _performance.Evaluate(edit.Design);
            int[] previous = StageCorrespondence.Match(design.Stages, edit.Design.Stages);
            int affected = Affected(edit.Design, edit.Result.AffectedInstanceIds, before, after, previous);
            int was = affected >= 0 ? previous[affected] : -1;
            StageReadout old = was >= 0 && was < before.Stages.Count ? before.Stages[was] : null;
            StageReadout now = affected >= 0 ? after.Stages[affected] : null;
            return new PlacementPreview(edit.Result.Check, after.MassWet - before.MassWet, affected,
                old?.DeltaV ?? 0, now?.DeltaV ?? 0, old?.TwrIgnition ?? 0, now?.TwrIgnition ?? 0,
                before.DeltaVAsConfigured, after.DeltaVAsConfigured);
        }

        StagePerformance Before(VehicleDesign design)
        {
            if (!ReferenceEquals(design, _beforeDesign))
            {
                _before = _performance.Evaluate(design);
                _beforeDesign = design;
            }

            return _before;
        }

        static int Affected(VehicleDesign design, IReadOnlyList<int> created, StagePerformance before, StagePerformance after, int[] previous)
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

                int was = s < previous.Length ? previous[s] : -1;
                double prior = was >= 0 && was < before.Stages.Count ? before.Stages[was].StageWetMass : 0;
                double delta = after.Stages[s].StageWetMass - prior;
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
