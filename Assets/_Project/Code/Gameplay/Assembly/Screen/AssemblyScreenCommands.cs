using System.Collections.Generic;
using Spatium.Core.Assembly;
using Spatium.Core.Vehicles;

namespace Spatium.Gameplay.Assembly
{
    /// <inheritdoc cref="IAssemblyScreenCommands"/>
    /// <remarks>
    /// A tweak preview runs the very operation its commit runs (<see cref="IDesignOperations"/>, on the current design, not
    /// committed), so the preview refuses, clamps and skips exactly as the release will.
    /// </remarks>
    public sealed class AssemblyScreenCommands : IAssemblyScreenCommands
    {
        readonly IAssemblyModel _model;
        readonly IDesignOperations _operations;
        readonly IStagingEditor _staging;
        readonly IAssemblyScreenModelControl _screen;
        readonly IStageConditionChoices _conditions;

        public AssemblyScreenCommands(IAssemblyModel model, IDesignOperations operations, IStagingEditor staging, IAssemblyScreenModelControl screen,
            IStageConditionChoices conditions)
        {
            _model = model;
            _operations = operations;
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
                if (targets[i].Id == targetId && targetId != MissionTargetDefinition.None.Id)
                {
                    _screen.SetTarget(targets[i]);
                    return;
                }
            }

            // A design with no target (a stock copy, an older file) opens on the hall's default, the mission (first 30 seconds).
            _screen.SetTarget(_screen.DefaultTarget);
        }

        public void PreviewFill(int instanceId, ResourceId resource, double fraction) =>
            Preview(_operations.SetFill(_model.Editor.Design, instanceId, resource, Clamp01(fraction), EditScope.SymmetrySet));

        public void SetFill(int instanceId, ResourceId resource, double fraction) =>
            Record(_model.Editor.SetFill(instanceId, resource, Clamp01(fraction), EditScope.SymmetrySet));

        public void PreviewThrustLimit(int instanceId, double limit) =>
            Preview(_operations.SetThrustLimit(_model.Editor.Design, instanceId, limit, EditScope.SymmetrySet));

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

        /// <summary>Shows what the commit would make of the design (stage figures only); a refused tweak previews nothing.</summary>
        void Preview(DesignEdit edit)
        {
            if (edit.Result.IsApplied)
            {
                _screen.ShowPreview(edit.Design);
            }
            else
            {
                _screen.EndPreview();
            }
        }

        void Record(EditResult result)
        {
            _screen.EndPreview();
            _screen.RecordEdit(result);
        }

        static double Clamp01(double value) => value < 0 ? 0 : value > 1 ? 1 : value;
    }
}
