using System;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Assembly
{
    /// <summary>
    /// The assembly screen's editing form: the current design, the pure operations (<see cref="IDesignOperations"/>,
    /// <see cref="IStagingOperations"/>) and one command history. Every applied operation is one history step.
    /// </summary>
    public sealed class VehicleDesignEditor : IVehicleDesignEditor, IStagingEditor, IDesignUndo
    {
        readonly IDesignOperations _operations;
        readonly IStagingOperations _staging;
        readonly IDesignHistory _history;

        public VehicleDesignEditor(IDesignOperations operations, IStagingOperations staging, IDesignHistory history)
        {
            _operations = operations;
            _staging = staging;
            _history = history;
            Design = VehicleDesign.Empty(DesignNames.Untitled);
        }

        public VehicleDesign Design { get; private set; }
        public int Revision { get; private set; }
        public bool CanUndo => _history.UndoCount > 0;
        public bool CanRedo => _history.RedoCount > 0;
        public int UndoCount => _history.UndoCount;

        public void Load(VehicleDesign design)
        {
            Design = design ?? throw new ArgumentNullException(nameof(design));
            _history.Clear();
            Revision++;
        }

        public EditResult Undo() => Step(_history.TryUndo(out VehicleDesign design), design);

        public EditResult Redo() => Step(_history.TryRedo(out VehicleDesign design), design);

        public EditResult Place(DesignPlacement placement) => Apply(_operations.Place(Design, placement));
        public EditResult AddRoot(string partId) => Apply(_operations.AddRoot(Design, partId));
        public EditResult AddPart(string partId, string ownNodeId, AttachTarget target, int symmetry, int rollSteps = 0) =>
            Apply(_operations.AddPart(Design, partId, ownNodeId, target, symmetry, rollSteps));
        public EditResult AddLoose(string partId) => Apply(_operations.AddLoose(Design, partId));
        public EditResult FillEngineCluster(string enginePartId, int mountInstanceId, string engineNodeId, int rollSteps = 0) =>
            Apply(_operations.FillEngineCluster(Design, enginePartId, mountInstanceId, engineNodeId, rollSteps));
        public EditResult Attach(int subAssemblyRoot, string ownNodeId, AttachTarget target, int symmetry, int rollSteps = 0) =>
            Apply(_operations.Attach(Design, subAssemblyRoot, ownNodeId, target, symmetry, rollSteps));
        public EditResult Detach(int instanceId, EditScope scope) => Apply(_operations.Detach(Design, instanceId, scope));
        public EditResult DeletePart(int instanceId, EditScope scope) => Apply(_operations.DeletePart(Design, instanceId, scope));
        public EditResult DeleteSubAssembly(int instanceId, EditScope scope) => Apply(_operations.DeleteSubAssembly(Design, instanceId, scope));
        public EditResult DeleteLoose() => Apply(_operations.DeleteLoose(Design));
        public EditResult Duplicate(int instanceId) => Apply(_operations.Duplicate(Design, instanceId));
        public EditResult Rotate(int instanceId, int steps, EditScope scope) => Apply(_operations.Rotate(Design, instanceId, steps, scope));
        public EditResult MakeRoot(int instanceId) => Apply(_operations.MakeRoot(Design, instanceId));
        public EditResult BreakSymmetry(int instanceId) => Apply(_operations.BreakSymmetry(Design, instanceId));
        public EditResult SetFill(int instanceId, ResourceId resource, double fraction, EditScope scope) => Apply(_operations.SetFill(Design, instanceId, resource, fraction, scope));
        public EditResult SetThrustLimit(int instanceId, double limit, EditScope scope) => Apply(_operations.SetThrustLimit(Design, instanceId, limit, scope));
        public EditResult SetPreviewDeployed(int instanceId, bool deployed, EditScope scope) => Apply(_operations.SetPreviewDeployed(Design, instanceId, deployed, scope));
        public EditResult Rename(string name) => Apply(_operations.Rename(Design, name));

        public EditResult MoveToStage(int instanceId, int stageIndex, EditScope scope) => Apply(_staging.MoveToStage(Design, instanceId, stageIndex, scope));
        public EditResult MoveToNewStage(int instanceId, int insertAt, EditScope scope) => Apply(_staging.MoveToNewStage(Design, instanceId, insertAt, scope));
        public EditResult Unstage(int instanceId, EditScope scope) => Apply(_staging.Unstage(Design, instanceId, scope));
        public EditResult MoveStage(int from, int to) => Apply(_staging.MoveStage(Design, from, to));
        public EditResult AddStage(int insertAt) => Apply(_staging.AddStage(Design, insertAt));
        public EditResult RemoveStage(int stageIndex) => Apply(_staging.RemoveStage(Design, stageIndex));
        public EditResult SetStageCondition(int stageIndex, StageCondition condition) => Apply(_staging.SetStageCondition(Design, stageIndex, condition));
        public EditResult SetAllStageConditions(StageCondition condition) => Apply(_staging.SetAllStageConditions(Design, condition));
        public EditResult ResetToAuto() => Apply(_staging.ResetToAuto(Design));

        EditResult Apply(DesignEdit edit)
        {
            if (edit.Result.IsApplied)
            {
                _history.Record(Design, edit.Design);
                Design = edit.Design;
                Revision++;
            }

            return edit.Result;
        }

        EditResult Step(bool available, VehicleDesign design)
        {
            if (!available)
            {
                return EditResult.Refused(EditRefusal.HistoryEmpty);
            }

            Design = design;
            Revision++;
            return EditResult.Applied(null);
        }
    }
}
