using Spatium.Core.Vehicles;

namespace Spatium.Core.Assembly
{
    /// <summary>
    /// The reference <see cref="IStageActionTable"/> — the one place the assembly reads module kinds for staging. A part
    /// with several activatable modules takes the first of: engine (ignite), launch clamp (release), parachute (deploy),
    /// fairing (jettison), decoupler (jettison when mounted on a shared plane, else separate).
    /// </summary>
    public sealed class StageActionTable : IStageActionTable
    {
        readonly IPartCatalog _parts;
        readonly NodeKindTable _kinds;

        public StageActionTable(IPartCatalog parts, NodeKindTable kinds)
        {
            _parts = parts;
            _kinds = kinds;
        }

        public StageAction ActionOf(VehicleDesign design, int instanceId)
        {
            if (!design.TryGetPart(instanceId, out DesignPart part) || !_parts.TryGet(part.PartId, out PartDefinition definition))
            {
                return StageAction.None;
            }

            StageAction best = StageAction.None;
            int bestRank = int.MaxValue;
            for (int m = 0; m < definition.Modules.Count; m++)
            {
                IPartModuleDefinition module = definition.Modules[m];
                StageAction action = StageAction.None;
                int rank = int.MaxValue;
                if (module is EngineModuleDefinition) { action = StageAction.Ignite; rank = 0; }
                else if (module is LaunchClampModuleDefinition) { action = StageAction.Release; rank = 1; }
                else if (module is ParachuteModuleDefinition) { action = StageAction.Deploy; rank = 2; }
                else if (module is FairingModuleDefinition) { action = StageAction.Jettison; rank = 3; }
                else if (module is DecouplerModuleDefinition) { action = SharedPlane(design, part, definition) ? StageAction.Jettison : StageAction.Separate; rank = 4; }

                if (rank < bestRank)
                {
                    bestRank = rank;
                    best = action;
                }
            }

            return best;
        }

        bool SharedPlane(VehicleDesign design, DesignPart part, PartDefinition definition)
        {
            if (!part.Attachment.IsAttached || !design.TryGetPart(part.Attachment.ParentInstanceId, out DesignPart parent)
                || !_parts.TryGet(parent.PartId, out PartDefinition parentDefinition))
            {
                return false;
            }

            definition.TryGetAttachNode(part.Attachment.OwnNodeId, out AttachNodeDefinition own);
            parentDefinition.TryGetAttachNode(part.Attachment.ParentNodeId, out AttachNodeDefinition node);
            return AttachmentGeometry.Facing(_kinds, own, node) == NodeFacing.SharedPlane;
        }
    }
}
