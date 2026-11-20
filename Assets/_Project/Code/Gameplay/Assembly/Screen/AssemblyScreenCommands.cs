using System.Collections.Generic;
using Spatium.Core.Assembly;
using Spatium.Core.Vehicles;

namespace Spatium.Gameplay.Assembly
{
    /// <inheritdoc cref="IAssemblyScreenCommands"/>
    public sealed class AssemblyScreenCommands : IAssemblyScreenCommands
    {
        readonly IAssemblyModel _model;
        readonly IStagingEditor _staging;
        readonly IAssemblyScreenModelControl _screen;
        readonly StageConditionChoices _conditions;

        public AssemblyScreenCommands(IAssemblyModel model, IStagingEditor staging, IAssemblyScreenModelControl screen, StageConditionChoices conditions)
        {
            _model = model;
            _staging = staging;
            _screen = screen;
            _conditions = conditions;
        }

        public void SelectTarget(int index)
        {
            IReadOnlyList<MissionTargetDefinition> targets = _screen.Targets;
            _screen.SetTarget(index >= 0 && index < targets.Count ? targets[index] : MissionTargetDefinition.None);
        }

        public void SelectCustomTarget(double deltaV) =>
            _screen.SetTarget(deltaV > 0 ? MissionTargetDefinition.Custom(deltaV) : MissionTargetDefinition.None);

        public void SelectTargetById(string targetId)
        {
            IReadOnlyList<MissionTargetDefinition> targets = _screen.Targets;
            for (int i = 0; i < targets.Count; i++)
            {
                if (targets[i].Id == targetId)
                {
                    _screen.SetTarget(targets[i]);
                    return;
                }
            }

            _screen.SetTarget(MissionTargetDefinition.None);
        }

        public void PreviewFill(int instanceId, ResourceId resource, double fraction) =>
            Preview(instanceId, tweaks => tweaks.WithFill(resource, fraction));

        public void SetFill(int instanceId, ResourceId resource, double fraction) =>
            Record(_model.Editor.SetFill(instanceId, resource, Clamp01(fraction), EditScope.SymmetrySet));

        public void PreviewThrustLimit(int instanceId, double limit) => Preview(instanceId, tweaks => tweaks.WithThrustLimit(limit));

        public void SetThrustLimit(int instanceId, double limit) => Record(_model.Editor.SetThrustLimit(instanceId, limit, EditScope.SymmetrySet));

        public void CancelPreview() => _screen.EndPreview();

        public void Detach(int instanceId) => Record(_model.Editor.Detach(instanceId, EditScope.SymmetrySet));

        public void MakeRoot(int instanceId) => Record(_model.Editor.MakeRoot(instanceId));

        public void DeleteLoose() => Record(_model.Editor.DeleteLoose());

        public void MoveToStage(int instanceId, int stageIndex) => Record(_staging.MoveToStage(instanceId, stageIndex, EditScope.SymmetrySet));

        public void MoveToNewStage(int instanceId, int insertAt) => Record(_staging.MoveToNewStage(instanceId, insertAt, EditScope.SymmetrySet));

        public void Unstage(int instanceId) => Record(_staging.Unstage(instanceId, EditScope.SymmetrySet));

        public void MoveStage(int from, int to) => Record(_staging.MoveStage(from, to));

        public void RemoveStage(int stageIndex) => Record(_staging.RemoveStage(stageIndex));

        public void SetStageCondition(int stageIndex, int choice)
        {
            if (choice >= 0 && choice < _conditions.All.Count)
            {
                Record(_staging.SetStageCondition(stageIndex, _conditions.All[choice]));
            }
        }

        public void SetAllStageConditions(int choice)
        {
            if (choice >= 0 && choice < _conditions.All.Count)
            {
                Record(_staging.SetAllStageConditions(_conditions.All[choice]));
            }
        }

        public void ResetStagingToAuto() => Record(_staging.ResetToAuto());

        /// <summary>The design with the part's symmetry set re-tweaked, evaluated for the stage figures only (not committed).</summary>
        void Preview(int instanceId, System.Func<PartTweaks, PartTweaks> tweak)
        {
            VehicleDesign design = _model.Editor.Design;
            if (!design.Contains(instanceId))
            {
                return;
            }

            IReadOnlyList<int> set = design.SymmetrySet(instanceId);
            var parts = new List<DesignPart>(design.Parts.Count);
            for (int i = 0; i < design.Parts.Count; i++)
            {
                DesignPart part = design.Parts[i];
                parts.Add(Contains(set, part.InstanceId) ? part.WithTweaks(tweak(part.Tweaks)) : part);
            }

            _screen.ShowPreview(design.WithParts(parts, design.RootInstanceId, design.NextInstanceId, design.NextSymmetryGroup));
        }

        void Record(EditResult result)
        {
            _screen.EndPreview();
            _screen.RecordEdit(result);
        }

        static bool Contains(IReadOnlyList<int> ids, int id)
        {
            for (int i = 0; i < ids.Count; i++)
            {
                if (ids[i] == id)
                {
                    return true;
                }
            }

            return false;
        }

        static double Clamp01(double value) => value < 0 ? 0 : value > 1 ? 1 : value;
    }
}
