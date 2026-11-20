using Spatium.Core.Vehicles;

namespace Spatium.Core.Assembly
{
    /// <summary>
    /// The part edits as pure functions of a design (the one home of the editing rules): each returns the edited design —
    /// staging already brought up to date by <see cref="IStagingOperations.Normalise"/> — or the input with a refusal.
    /// <see cref="IVehicleDesignEditor"/> adds the history; the ghost preview applies them to a copy. Semantics as documented
    /// on <see cref="IVehicleDesignEditor"/>.
    /// </summary>
    public interface IDesignOperations
    {
        DesignEdit AddRoot(VehicleDesign design, string partId);
        DesignEdit AddPart(VehicleDesign design, string partId, string ownNodeId, AttachTarget target, int symmetry);
        DesignEdit AddLoose(VehicleDesign design, string partId);
        DesignEdit FillEngineCluster(VehicleDesign design, string enginePartId, int mountInstanceId, string engineNodeId);
        DesignEdit Attach(VehicleDesign design, int subAssemblyRoot, string ownNodeId, AttachTarget target, int symmetry);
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
