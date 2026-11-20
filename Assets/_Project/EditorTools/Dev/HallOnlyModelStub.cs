using System;
using Spatium.Core.Assembly;
using Spatium.Core.Math;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Assembly;

namespace Spatium.EditorTools.Dev
{
    /// <summary>
    /// TEMPORARY dev stub (delete when T1's implementations land): an always-empty assembly model, so the hall's look can be
    /// captured before the Core editor exists. Every edit is refused.
    /// </summary>
    sealed class HallOnlyModelStub : IAssemblyModel, IVehicleDesignEditor, IDesignUndo, IDesignGeometry
    {
        static readonly EditResult No = EditResult.Refused(EditRefusal.UnknownPart);

        public IVehicleDesignEditor Editor => this;
        public IDesignUndo Undo => this;
        public IAttachmentRules Rules => null;
        public IDesignGeometry Geometry => this;
        public IPlacementPreview Preview => null;
        public IDesignBlueprintConverter Converter => null;
        public AssemblySettings Settings => AssemblySettings.Default;

        public VehicleDesign Design { get; private set; } = VehicleDesign.Empty("Hall only");
        public int Revision { get; private set; }

        public void Load(VehicleDesign design)
        {
            Design = VehicleDesign.Empty(design.Name);
            Revision++;
        }

        public DesignGeometry Derive(VehicleDesign design) =>
            new DesignGeometry(Array.Empty<DerivedPlacement>(), Array.Empty<DesignNode>(), 0, 0, 0);

        public void PlaceGhost(VehicleDesign design, string partId, string ownNodeId, AttachTarget target, int rollSteps, out Vector3d position, out QuaternionD rotation)
        {
            position = default;
            rotation = QuaternionD.Identity;
        }

        public bool CanUndo => false;
        public bool CanRedo => false;
        public int UndoCount => 0;
        EditResult IDesignUndo.Undo() => No;
        public EditResult Redo() => No;
        public EditResult AddRoot(string partId) => No;
        public EditResult AddPart(string partId, string ownNodeId, AttachTarget target, int symmetry) => No;
        public EditResult AddLoose(string partId) => No;
        public EditResult FillEngineCluster(string enginePartId, int mountInstanceId, string engineNodeId) => No;
        public EditResult Attach(int subAssemblyRoot, string ownNodeId, AttachTarget target, int symmetry) => No;
        public EditResult Detach(int instanceId, EditScope scope) => No;
        public EditResult DeletePart(int instanceId, EditScope scope) => No;
        public EditResult DeleteSubAssembly(int instanceId, EditScope scope) => No;
        public EditResult DeleteLoose() => No;
        public EditResult Duplicate(int instanceId) => No;
        public EditResult Rotate(int instanceId, int steps, EditScope scope) => No;
        public EditResult MakeRoot(int instanceId) => No;
        public EditResult BreakSymmetry(int instanceId) => No;
        public EditResult SetFill(int instanceId, ResourceId resource, double fraction, EditScope scope) => No;
        public EditResult SetThrustLimit(int instanceId, double limit, EditScope scope) => No;
        public EditResult SetPreviewDeployed(int instanceId, bool deployed, EditScope scope) => No;
        public EditResult Rename(string name) => No;
    }
}
