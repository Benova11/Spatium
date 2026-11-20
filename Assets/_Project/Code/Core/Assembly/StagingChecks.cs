using System.Collections.Generic;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Assembly
{
    /// <summary>
    /// The reference <see cref="IStagingChecks"/>, over <see cref="StagingTopology"/>:
    /// <list type="number">
    /// <item>a stage fires a separation and ignites an engine on its far side;</item>
    /// <item>an engine in the segment just above a stack separation is lit in an earlier stage;</item>
    /// <item>parachutes deploy before the capsule separation (the stack separation next to the command part's segment);</item>
    /// <item>parachutes deploy before the jettison or separation that drops a heat shield (only when one is staged);</item>
    /// <item>a jettison fires at or before lift-off (the clamps' release, or without clamps the first ignition);</item>
    /// <item>an activatable part other than a clamp is in no stage (one issue per part definition);</item>
    /// <item>clamps are in no stage (blocker).</item>
    /// </list>
    /// </summary>
    public sealed class StagingChecks : IStagingChecks
    {
        readonly IStagingTopologyBuilder _topology;
        readonly IPartCatalog _parts;

        public StagingChecks(IStagingTopologyBuilder topology, IPartCatalog parts)
        {
            _topology = topology;
            _parts = parts;
        }

        public IReadOnlyList<StagingIssue> Check(VehicleDesign design)
        {
            StagingTopology topology = _topology.Build(design);
            var issues = new List<StagingIssue>();
            if (topology.Parts.Count == 0)
            {
                return issues;
            }

            List<int> engines = topology.PartsWith(StageAction.Ignite);

            // 1. Engine below the decoupler it fires.
            for (int c = 0; c < topology.Cuts.Count; c++)
            {
                StagingCut cut = topology.Cuts[c];
                int stage = design.StageOf(cut.PartInstanceId);
                if (cut.Action != StageAction.Separate || stage < 0)
                {
                    continue;
                }

                List<int> dropped = Filter(engines, e => design.StageOf(e) == stage && Contains(cut.FarParts, e));
                if (dropped.Count > 0)
                {
                    issues.Add(new StagingIssue(StagingCheckId.EngineBelowDecouplerLitInItsStage, CheckSeverity.Caution, stage, -1, dropped));
                }
            }

            // 2. Engine above a stack separation lit earlier.
            for (int c = 0; c < topology.Cuts.Count; c++)
            {
                StagingCut cut = topology.Cuts[c];
                int separation = design.StageOf(cut.PartInstanceId);
                if (cut.Action != StageAction.Separate || cut.IsRadial || separation < 0)
                {
                    continue;
                }

                List<int> early = Filter(engines, e => topology.Segment[e] == cut.NearSegment && design.StageOf(e) >= 0 && design.StageOf(e) < separation);
                if (early.Count > 0)
                {
                    issues.Add(new StagingIssue(StagingCheckId.EngineAboveDecouplerLitEarlier, CheckSeverity.Caution, MinStage(design, early), separation, early));
                }
            }

            List<int> chutes = topology.PartsWith(StageAction.Deploy);
            int chuteStage = MinStage(design, chutes);

            // 3. Chutes before the capsule separates.
            int capsuleSeparation = -1;
            for (int c = 0; c < topology.Cuts.Count; c++)
            {
                StagingCut cut = topology.Cuts[c];
                int stage = design.StageOf(cut.PartInstanceId);
                if (cut.Action == StageAction.Separate && !cut.IsRadial && cut.NearSegment == 0 && stage >= 0)
                {
                    capsuleSeparation = capsuleSeparation < 0 ? stage : System.Math.Min(capsuleSeparation, stage);
                }
            }

            if (chuteStage >= 0 && capsuleSeparation >= 0 && chuteStage < capsuleSeparation)
            {
                issues.Add(new StagingIssue(StagingCheckId.ChutesBeforeCapsuleSeparation, CheckSeverity.Caution, chuteStage, capsuleSeparation, Staged(design, chutes)));
            }

            // 4. Chutes before the heat shield goes.
            int shieldDrop = -1;
            for (int c = 0; c < topology.Cuts.Count; c++)
            {
                StagingCut cut = topology.Cuts[c];
                int stage = design.StageOf(cut.PartInstanceId);
                if (stage >= 0 && HasHeatShield(design, cut.FarParts))
                {
                    shieldDrop = shieldDrop < 0 ? stage : System.Math.Min(shieldDrop, stage);
                }
            }

            if (chuteStage >= 0 && shieldDrop >= 0 && chuteStage < shieldDrop)
            {
                issues.Add(new StagingIssue(StagingCheckId.ChutesBeforeHeatShieldJettison, CheckSeverity.Caution, chuteStage, shieldDrop, Staged(design, chutes)));
            }

            // 5. Fairing at lift-off.
            List<int> clamps = topology.PartsWith(StageAction.Release);
            int liftOff = clamps.Count > 0 ? MinStage(design, clamps) : MinStage(design, engines);
            if (liftOff >= 0)
            {
                List<int> early = Filter(topology.PartsWith(StageAction.Jettison), j => design.StageOf(j) >= 0 && design.StageOf(j) <= liftOff);
                if (early.Count > 0)
                {
                    issues.Add(new StagingIssue(StagingCheckId.FairingInLiftOffStage, CheckSeverity.Caution, MinStage(design, early), liftOff, early));
                }
            }

            // 6. Activatable parts unstaged, per definition.
            var byDefinition = new List<KeyValuePair<string, List<int>>>();
            for (int i = 0; i < topology.Parts.Count; i++)
            {
                int id = topology.Parts[i];
                StageAction action = topology.ActionOf(id);
                if (action == StageAction.None || action == StageAction.Release || design.StageOf(id) >= 0)
                {
                    continue;
                }

                design.TryGetPart(id, out DesignPart part);
                int at = byDefinition.FindIndex(kv => kv.Key == part.PartId);
                if (at < 0)
                {
                    byDefinition.Add(new KeyValuePair<string, List<int>>(part.PartId, new List<int>()));
                    at = byDefinition.Count - 1;
                }

                byDefinition[at].Value.Add(id);
            }

            for (int i = 0; i < byDefinition.Count; i++)
            {
                issues.Add(new StagingIssue(StagingCheckId.ActivatablePartUnstaged, CheckSeverity.Caution, -1, -1, byDefinition[i].Value));
            }

            // 7. Clamps unstaged.
            List<int> loose = Filter(clamps, id => design.StageOf(id) < 0);
            if (loose.Count > 0)
            {
                issues.Add(new StagingIssue(StagingCheckId.ClampsUnstaged, CheckSeverity.Blocker, -1, -1, loose));
            }

            return issues;
        }

        bool HasHeatShield(VehicleDesign design, IReadOnlyCollection<int> parts)
        {
            foreach (int id in parts)
            {
                design.TryGetPart(id, out DesignPart part);
                if (_parts.TryGet(part.PartId, out PartDefinition definition))
                {
                    for (int m = 0; m < definition.Modules.Count; m++)
                    {
                        if (definition.Modules[m] is HeatShieldModuleDefinition)
                        {
                            return true;
                        }
                    }
                }
            }

            return false;
        }

        static bool Contains(IReadOnlyCollection<int> set, int id) => set is HashSet<int> hash ? hash.Contains(id) : new List<int>(set).Contains(id);

        static List<int> Filter(List<int> ids, System.Predicate<int> keep)
        {
            var list = new List<int>();
            for (int i = 0; i < ids.Count; i++)
            {
                if (keep(ids[i]))
                {
                    list.Add(ids[i]);
                }
            }

            return list;
        }

        static List<int> Staged(VehicleDesign design, List<int> ids) => Filter(ids, id => design.StageOf(id) >= 0);

        /// <summary>The earliest stage any of <paramref name="ids"/> is in; −1 when none is staged.</summary>
        static int MinStage(VehicleDesign design, List<int> ids)
        {
            int min = -1;
            for (int i = 0; i < ids.Count; i++)
            {
                int stage = design.StageOf(ids[i]);
                if (stage >= 0 && (min < 0 || stage < min))
                {
                    min = stage;
                }
            }

            return min;
        }
    }
}
