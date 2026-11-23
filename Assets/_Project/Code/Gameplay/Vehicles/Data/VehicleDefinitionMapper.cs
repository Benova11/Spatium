using System.Collections.Generic;
using Spatium.Core.Math;
using Spatium.Core.Structure;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Flight;

namespace Spatium.Gameplay.Vehicles.Data
{
    /// <summary>The one place part and vehicle assets become Core definitions (rules §9).</summary>
    public static class VehicleDefinitionMapper
    {
        public static PartCatalog ToCatalog(PartLibraryAsset library)
        {
            var definitions = new List<PartDefinition>(library.Parts.Count);
            for (int i = 0; i < library.Parts.Count; i++)
            {
                definitions.Add(ToDefinition(library.Parts[i]));
            }

            return new PartCatalog(definitions);
        }

        public static VehicleBlueprint ToBlueprint(VehicleBlueprintAsset asset)
        {
            var parts = new List<PartPlacement>(asset.Parts.Count);
            for (int i = 0; i < asset.Parts.Count; i++)
            {
                VehicleBlueprintAsset.Placement p = asset.Parts[i];
                QuaternionD rotation =
                    QuaternionD.AxisAngle(Vector3d.UnitZ, p.spinDegrees * MathD.DegreesToRadians)
                    * QuaternionD.AxisAngle(Vector3d.UnitX, p.flipDegrees * MathD.DegreesToRadians);
                parts.Add(new PartPlacement(p.instanceId, p.part.Id, p.parentInstanceId, p.attachNode, p.parentAttachNode,
                    new Vector3d(p.x, p.y, p.z), rotation));
            }

            var stages = new List<BlueprintStage>(asset.Stages.Count);
            for (int i = 0; i < asset.Stages.Count; i++)
            {
                stages.Add(new BlueprintStage(new List<int>(asset.Stages[i].partInstanceIds), asset.Stages[i].role));
            }

            return new VehicleBlueprint(asset.VehicleName, parts, stages, ascentStageLimit: asset.AscentStageLimit < 0 ? VehicleBlueprint.AllStages : asset.AscentStageLimit);
        }

        /// <summary>A stock vehicle's ascent program data in SI (degrees → rad, g → m/s²).</summary>
        public static VehicleAscentProgram ToAscentProgram(AscentProgramData data) =>
            data == null
                ? VehicleAscentProgram.Defaults
                : VehicleAscentProgram.Tuned(data.pitchOverSpeed, data.pitchKickDegrees * MathD.DegreesToRadians,
                    data.maxAccelerationG * PhysicalConstants.StandardGravity, data.maxDynamicPressure, data.handoverDynamicPressure, data.handoverAltitude);

        static PartDefinition ToDefinition(PartAsset asset)
        {
            var nodes = new List<AttachNodeDefinition>(asset.AttachNodes.Count);
            for (int i = 0; i < asset.AttachNodes.Count; i++)
            {
                AttachNodeData n = asset.AttachNodes[i];
                nodes.Add(new AttachNodeDefinition(n.id, new Vector3d(n.x, n.y, n.z),
                    new Vector3d(n.directionX, n.directionY, n.directionZ).Normalized, n.size));
            }

            var modules = new List<IPartModuleDefinition>(asset.Modules.Count);
            for (int i = 0; i < asset.Modules.Count; i++)
            {
                modules.Add(asset.Modules[i].ToDefinition());
            }

            // A part sized to its loads names its design compression; otherwise Core derives limits by its fallback rule.
            StructuralLimits structure = asset.DesignCompression > 0
                ? StructuralLimitRules.ForDesignCompression(asset.Radius, asset.Length, modules, asset.DesignCompression)
                : null;
            return new PartDefinition(asset.Id, asset.DisplayName, asset.DryMass, asset.Radius, asset.Length,
                new Vector3d(asset.CentreOfMassX, asset.CentreOfMassY, asset.CentreOfMassZ), nodes, modules, AeroShapeTable.Resolve(asset.Aero, asset.Id, asset.Radius, asset.Length), structure);
        }
    }
}
