using Spatium.Core.Vehicles;

namespace Spatium.Core.Assembly
{
    /// <summary>
    /// The part edits as pure functions of a design (the one home of the editing rules): each returns the edited design —
    /// staging already brought up to date by <see cref="IStagingOperations.Normalise"/> — or the input with a refusal.
    /// <see cref="IVehicleDesignEditor"/> adds the history; the ghost preview applies <see cref="Place"/> to a copy. Semantics
    /// as documented on <see cref="IVehicleDesignEditor"/>. <c>rollSteps</c> rolls each placed part (and each symmetry copy)
    /// about its attachment axis as part of the same edit.
    /// </summary>
    public interface IDesignOperations
    {
        /// <summary>The placement the hall's click commits (and the ghost previews): dispatches on <see cref="DesignPlacement.Kind"/>.</summary>
        DesignEdit Place(VehicleDesign design, DesignPlacement placement);
        DesignEdit AddRoot(VehicleDesign design, string partId);
        DesignEdit AddPart(VehicleDesign design, string partId, string ownNodeId, AttachTarget target, int symmetry, int rollSteps = 0);
        DesignEdit AddLoose(VehicleDesign design, string partId);
        DesignEdit FillEngineCluster(VehicleDesign design, string enginePartId, int mountInstanceId, string engineNodeId, int rollSteps = 0);
        DesignEdit Attach(VehicleDesign design, int subAssemblyRoot, string ownNodeId, AttachTarget target, int symmetry, int rollSteps = 0);
        DesignEdit Detach(VehicleDesign design, int instanceId, EditScope scope);
        DesignEdit DeletePart(VehicleDesign design, int instanceId, EditScope scope);
        DesignEdit DeleteSubAssembly(VehicleDesign design, int instanceId, EditScope scope);
        DesignEdit DeleteLoose(VehicleDesign design);
        DesignEdit Duplicate(VehicleDesign design, int instanceId);
        DesignEdit Rotate(VehicleDesign design, int instanceId, int steps, EditScope scope);
        DesignEdit MakeRoot(VehicleDesign design, int instanceId);
        DesignEdit BreakSymmetry(VehicleDesign design, int instanceId);
        DesignEdit SetFill(VehicleDesign design, int instanceId, ResourceId resource, double fraction, EditScope scope);
        DesignEdit SetThrustLimit(VehicleDesign design, int instanceId, double limit, EditScope scope);
        DesignEdit SetPreviewDeployed(VehicleDesign design, int instanceId, bool deployed, EditScope scope);
        DesignEdit Rename(VehicleDesign design, string name);
    }
}
