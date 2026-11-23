using System;
using System.Collections.Generic;
using Spatium.Core.Assembly;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Assembly;

namespace Spatium.Tests.EditMode.UI
{
    /// <summary>
    /// The screen's read model and commands as the craft file session uses them: no analysis yet (no card figures), target
    /// None, and target selections recorded. Every other member is inert.
    /// </summary>
    public sealed class FakeAssemblyScreen : IAssemblyScreenModel, IAssemblyScreenCommands
    {
        public int Revision => 0;
        public VehicleDesign Design => null;
        public bool HasVehicle => false;
        public DesignReadout Readout => null;
        public StagePerformance Stages => StagePerformance.Empty;
        public bool IsPreviewing => false;
        public DesignChecklist Checklist => new DesignChecklist(null);
        public LaunchVerdict LaunchVerdict => default;
        public bool CanLaunch => false;
        public ChecklistItem FirstBlocker => null;
        public MissionTargetDefinition Target => MissionTargetDefinition.None;
        public IReadOnlyList<MissionTargetDefinition> Targets => Array.Empty<MissionTargetDefinition>();
        public MissionTargetDefinition DefaultTarget => MissionTargetDefinition.None;
        public BudgetStrip Budget => null;
        public EditResult LastEdit => default;
        public int LastEditRevision => 0;
        public int AnalysisCount => 0;

        /// <summary>The last target id an opened craft asked for.</summary>
        public string SelectedTargetId { get; private set; }

        public void SelectTarget(int index) => SelectedTargetId = null;
        public void SelectCustomTarget(double deltaV) { }
        public void SelectTargetById(string targetId) => SelectedTargetId = targetId;
        public void PreviewFill(int instanceId, ResourceId resource, double fraction) { }
        public void SetFill(int instanceId, ResourceId resource, double fraction) { }
        public void PreviewThrustLimit(int instanceId, double limit) { }
        public void SetThrustLimit(int instanceId, double limit) { }
        public void CancelPreview() { }
        public void Detach(int instanceId) { }
        public void MakeRoot(int instanceId) { }
        public void DeleteLoose() { }
        public void MoveToStage(int instanceId, int stageIndex) { }
        public void MoveToNewStage(int instanceId, int insertAt) { }
        public void Unstage(int instanceId) { }
        public void MoveStage(int from, int to) { }
        public void RemoveStage(int stageIndex) { }
        public void SetStageCondition(int stageIndex, int choice) { }
        public void SetAllStageConditions(int choice) { }
        public void ResetStagingToAuto() { }
    }
}
