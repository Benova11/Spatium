using System.Collections.Generic;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Assembly
{
    /// <summary>
    /// The reference <see cref="IDesignChecklist"/>. Severities: the blockers of <see cref="ChecklistItemId"/>; Δv short,
    /// a connection over its design limit (failure / <c>StructuralLimitRules.UltimateFactor</c>) or over failure, engine without propellant, unbalanced thrust,
    /// a weak ascent stage, a lift-off T/W below the ascent estimate's floor and CoP ahead without gimbal authority are cautions; CoP ahead held by the gimbals, a connection held within its design limit only by the ascent
    /// program's acceleration limit, and taller than the hall are advisories; staging issues keep their own severity. An empty hall has no items.
    /// </summary>
    public sealed class DesignChecklistService : IDesignChecklist
    {
        readonly IStagingChecks _staging;
        readonly IMissingParts _missing;
        readonly IPartCatalog _parts;
        readonly AssemblySettings _settings;

        public DesignChecklistService(IStagingChecks staging, IMissingParts missing, IPartCatalog parts, AssemblySettings settings)
        {
            _staging = staging;
            _missing = missing;
            _parts = parts;
            _settings = settings;
        }

        public DesignChecklist Evaluate(DesignReadout readout)
        {
            var items = new List<ChecklistItem>();
            VehicleDesign design = readout.Design;
            if (design.Parts.Count == 0)
            {
                return new DesignChecklist(items);
            }

            StagePerformance performance = readout.Performance;
            if (!HasCommandPart(design))
            {
                items.Add(Item(ChecklistItemId.NoCommandPart, CheckSeverity.Blocker));
            }

            bool staged = false;
            for (int s = 0; s < performance.Stages.Count && !staged; s++)
            {
                staged = performance.Stages[s].Items.Count > 0;
            }

            if (!staged)
            {
                items.Add(Item(ChecklistItemId.EmptyStaging, CheckSeverity.Blocker));
            }
            else if (!performance.Stages[0].IsPropulsive)
            {
                items.Add(Item(ChecklistItemId.NoEngineInFirstStage, CheckSeverity.Blocker));
            }

            if (performance.LiftOffStage >= 0 && performance.LiftOffTwr < 1)
            {
                items.Add(new ChecklistItem(ChecklistItemId.LiftOffTwrBelowOne, CheckSeverity.Blocker,
                    new[] { new CheckValue(CheckValueKeys.Twr, performance.LiftOffTwr), new CheckValue(CheckValueKeys.Stage, performance.LiftOffStage) }, null));
            }

            for (int s = 0; s < performance.Stages.Count; s++)
            {
                StageReadout stage = performance.Stages[s];
                if (stage.IsPropulsive && stage.Index > performance.LiftOffStage && performance.LiftOffStage >= 0 && stage.Index <= design.AscentStageLimit
                    && stage.TwrIgnition < _settings.WeakStageThrustToWeight)
                {
                    items.Add(new ChecklistItem(ChecklistItemId.WeakAscentStage, CheckSeverity.Caution, new[]
                    {
                        new CheckValue(CheckValueKeys.Stage, stage.Index), new CheckValue(CheckValueKeys.Twr, stage.TwrIgnition),
                        new CheckValue(CheckValueKeys.Limit, _settings.WeakStageThrustToWeight),
                    }, null));
                }
            }

            var loose = new List<int>();
            var missing = new List<int>();
            for (int i = 0; i < design.Parts.Count; i++)
            {
                DesignPart part = design.Parts[i];
                if (!design.IsConnected(part.InstanceId))
                {
                    loose.Add(part.InstanceId);
                }

                if (_missing.IsMissing(part.PartId))
                {
                    missing.Add(part.InstanceId);
                }
            }

            if (loose.Count > 0)
            {
                items.Add(new ChecklistItem(ChecklistItemId.LooseParts, CheckSeverity.Blocker, new[] { new CheckValue(CheckValueKeys.Count, loose.Count) }, loose));
            }

            if (readout.PartCount > _settings.PartLimit)
            {
                items.Add(new ChecklistItem(ChecklistItemId.PartLimitExceeded, CheckSeverity.Blocker,
                    new[] { new CheckValue(CheckValueKeys.Count, readout.PartCount), new CheckValue(CheckValueKeys.Limit, _settings.PartLimit) }, null));
            }

            if (missing.Count > 0)
            {
                items.Add(new ChecklistItem(ChecklistItemId.MissingPart, CheckSeverity.Blocker, null, missing));
            }

            DeltaVBudget budget = readout.Budget;
            if (budget != null && budget.Target.Legs.Count > 0 && budget.Shortfall > 0)
            {
                items.Add(new ChecklistItem(ChecklistItemId.DeltaVShortOfTarget, CheckSeverity.Caution, new[]
                {
                    new CheckValue(CheckValueKeys.DeltaV, budget.Available), new CheckValue(CheckValueKeys.Required, budget.Required),
                    new CheckValue(CheckValueKeys.Shortfall, budget.Shortfall),
                }, null));
            }

            if (budget != null && budget.BeyondEstimate && performance.LiftOffTwr >= 1)
            {
                items.Add(new ChecklistItem(ChecklistItemId.AscentEstimateOutOfRange, CheckSeverity.Caution, new[]
                {
                    new CheckValue(CheckValueKeys.Twr, performance.LiftOffTwr), new CheckValue(CheckValueKeys.Limit, budget.EstimateFloor),
                }, null));
            }

            CentresReadout centres = readout.Centres;
            if (centres != null && centres.HasCentreOfPressure && centres.CopMargin < 0)
            {
                items.Add(new ChecklistItem(ChecklistItemId.CentreOfPressureAhead, centres.ControlAuthorityOk ? CheckSeverity.Advisory : CheckSeverity.Caution, new[]
                {
                    new CheckValue(CheckValueKeys.CopMargin, centres.CopMargin), new CheckValue(CheckValueKeys.AeroMoment, centres.AeroMomentAtMaxQ),
                    new CheckValue(CheckValueKeys.GimbalMoment, centres.GimbalMomentAvailable), new CheckValue(CheckValueKeys.ControlMargin, centres.ControlMargin),
                }, null));
            }

            for (int c = 0; c < readout.Connections.Count; c++)
            {
                ConnectionPrediction connection = readout.Connections[c];
                double utilisation = connection.WorstUtilisation;
                if (connection.WorstDesignLimitUtilisation < 1)
                {
                    AccelerationHeadroom headroom = connection.Headroom;
                    if (headroom.IsSet)
                    {
                        items.Add(new ChecklistItem(ChecklistItemId.ConnectionHeldByAccelerationLimit, CheckSeverity.Advisory, new[]
                        {
                            new CheckValue(CheckValueKeys.Stage, headroom.StageIndex), new CheckValue(CheckValueKeys.AccelerationAtLimit, headroom.AccelerationAtDesignLimit),
                            new CheckValue(CheckValueKeys.AccelerationLimit, headroom.Limit), new CheckValue(CheckValueKeys.Component, (int)headroom.Governing),
                        }, new[] { connection.ParentInstanceId, connection.ChildInstanceId }));
                    }

                    continue;
                }

                LoadCase loadCase = readout.LoadCases[connection.WorstCase];
                items.Add(new ChecklistItem(utilisation >= 1 ? ChecklistItemId.ConnectionOverLimit : ChecklistItemId.ConnectionOverDesignLimit, CheckSeverity.Caution, new[]
                    {
                        new CheckValue(CheckValueKeys.Utilisation, utilisation), new CheckValue(CheckValueKeys.DesignUtilisation, connection.WorstDesignLimitUtilisation),
                        new CheckValue(CheckValueKeys.LoadCase, (int)loadCase.Kind),
                        new CheckValue(CheckValueKeys.Stage, loadCase.StageIndex), new CheckValue(CheckValueKeys.Component, (int)connection.Governing),
                        new CheckValue(CheckValueKeys.AccelerationLimit, loadCase.IsAccelerationLimited ? loadCase.Acceleration : 0),
                    }, new[] { connection.ParentInstanceId, connection.ChildInstanceId }));
            }

            if (performance.EnginesWithoutPropellant.Count > 0)
            {
                items.Add(new ChecklistItem(ChecklistItemId.EngineWithoutPropellant, CheckSeverity.Caution, null, performance.EnginesWithoutPropellant));
            }

            // Without an engine lit in S1 (the blocker above says so) the first thrust is an upper stage's, not a lift-off thrust line.
            if (centres != null && centres.HasThrust && centres.ThrustLineOffset > centres.GimbalRange && performance.Stages.Count > 0
                && performance.Stages[0].IsPropulsive)
            {
                items.Add(new ChecklistItem(ChecklistItemId.UnbalancedThrust, CheckSeverity.Caution, new[]
                {
                    new CheckValue(CheckValueKeys.Offset, centres.ThrustLineOffset), new CheckValue(CheckValueKeys.GimbalRange, centres.GimbalRange),
                }, null));
            }

            IReadOnlyList<StagingIssue> issues = _staging.Check(design);
            for (int i = 0; i < issues.Count; i++)
            {
                items.Add(new ChecklistItem(ChecklistItemId.StagingIssue, issues[i].Severity, null, issues[i].PartInstanceIds, issues[i]));
            }

            if (readout.Geometry != null && readout.PartCount > 0 && readout.Geometry.Height > _settings.HallHeight)
            {
                items.Add(new ChecklistItem(ChecklistItemId.TallerThanHall, CheckSeverity.Advisory, new[]
                {
                    new CheckValue(CheckValueKeys.Height, readout.Geometry.Height), new CheckValue(CheckValueKeys.HallHeight, _settings.HallHeight),
                }, null));
            }

            var sorted = new List<KeyValuePair<int, ChecklistItem>>(items.Count);
            for (int i = 0; i < items.Count; i++)
            {
                sorted.Add(new KeyValuePair<int, ChecklistItem>(i, items[i]));
            }

            sorted.Sort((a, b) =>
            {
                int bySeverity = b.Value.Severity.CompareTo(a.Value.Severity);
                if (bySeverity != 0) return bySeverity;
                int byId = a.Value.Id.CompareTo(b.Value.Id);
                return byId != 0 ? byId : a.Key.CompareTo(b.Key);
            });
            var ordered = new List<ChecklistItem>(sorted.Count);
            for (int i = 0; i < sorted.Count; i++)
            {
                ordered.Add(sorted[i].Value);
            }

            return new DesignChecklist(ordered);
        }

        bool HasCommandPart(VehicleDesign design)
        {
            for (int i = 0; i < design.Parts.Count; i++)
            {
                DesignPart part = design.Parts[i];
                if (!design.IsConnected(part.InstanceId) || !_parts.TryGet(part.PartId, out PartDefinition definition))
                {
                    continue;
                }

                for (int m = 0; m < definition.Modules.Count; m++)
                {
                    if (definition.Modules[m] is CommandModuleDefinition)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        static ChecklistItem Item(ChecklistItemId id, CheckSeverity severity) => new ChecklistItem(id, severity, null, null);
    }
}
