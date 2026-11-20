using System.Collections.Generic;
using Spatium.Core.Math;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Assembly
{
    /// <summary>
    /// The reference <see cref="IAttachmentRules"/> over the data tables. Order of the checks: the parent exists and is not
    /// on the moving sub-assembly (cycle); both nodes exist; a pairing rule exists for their kinds (engines only where the
    /// rule says); stack diameters agree within <see cref="AssemblySettings.DiameterTolerance"/>; the parent's node holds no
    /// attachment of the same facing at the same radial position, is not the parent's own link, and the attaching node is
    /// not already used by the sub-assembly itself.
    /// </summary>
    public sealed class AttachmentRules : IAttachmentRules
    {
        const double SameOffset = 1e-6;

        readonly IPartCatalog _parts;
        readonly NodeKindTable _kinds;
        readonly NodePairingTable _pairings;
        readonly AssemblySettings _settings;

        public AttachmentRules(IPartCatalog parts, NodeKindTable kinds, NodePairingTable pairings, AssemblySettings settings)
        {
            _parts = parts;
            _kinds = kinds;
            _pairings = pairings;
            _settings = settings;
        }

        public NodeKind KindOf(string nodeId) => _kinds.KindOf(nodeId);

        public AttachCheck CheckPart(VehicleDesign design, string partId, string ownNodeId, AttachTarget target)
        {
            if (!_parts.TryGet(partId, out PartDefinition definition))
            {
                return Refuse(AttachCompatibility.UnknownPart);
            }

            return Check(design, definition, ownNodeId, target, null, -1);
        }

        public AttachCheck CheckSubAssembly(VehicleDesign design, int subAssemblyRoot, string ownNodeId, AttachTarget target)
        {
            if (!design.TryGetPart(subAssemblyRoot, out DesignPart top) || !_parts.TryGet(top.PartId, out PartDefinition definition))
            {
                return Refuse(AttachCompatibility.UnknownPart);
            }

            var moving = new HashSet<int>(design.SubAssembly(subAssemblyRoot));
            return Check(design, definition, ownNodeId, target, moving, subAssemblyRoot);
        }

        public bool TryFindOwnNode(VehicleDesign design, string partId, AttachTarget target, out string ownNodeId, out AttachCheck check)
        {
            ownNodeId = null;
            check = Refuse(AttachCompatibility.UnknownPart);
            if (!_parts.TryGet(partId, out PartDefinition definition))
            {
                return false;
            }

            check = Refuse(AttachCompatibility.UnknownNode);
            for (int i = 0; i < definition.AttachNodes.Count; i++)
            {
                AttachCheck candidate = Check(design, definition, definition.AttachNodes[i].Id, target, null, -1);
                if (candidate.IsOk)
                {
                    ownNodeId = definition.AttachNodes[i].Id;
                    check = candidate;
                    return true;
                }

                if (Rank(candidate.Compatibility) > Rank(check.Compatibility))
                {
                    check = candidate;
                }
            }

            return false;
        }

        AttachCheck Check(VehicleDesign design, PartDefinition definition, string ownNodeId, AttachTarget target, HashSet<int> moving, int movingRoot)
        {
            if (!design.TryGetPart(target.ParentInstanceId, out DesignPart parent) || !_parts.TryGet(parent.PartId, out PartDefinition parentDefinition))
            {
                return Refuse(AttachCompatibility.UnknownPart);
            }

            if (!parentDefinition.TryGetAttachNode(target.ParentNodeId, out AttachNodeDefinition parentNode)
                || !definition.TryGetAttachNode(ownNodeId, out AttachNodeDefinition ownNode))
            {
                return Refuse(AttachCompatibility.UnknownNode);
            }

            NodeKind ownKind = _kinds.KindOf(ownNode), parentKind = _kinds.KindOf(parentNode);
            NodeFacing facing = AttachmentGeometry.Facing(_kinds, ownNode, parentNode);
            if (moving != null && moving.Contains(parent.InstanceId))
            {
                return new AttachCheck(AttachCompatibility.Cycle, ownKind, parentKind, ownNode.Size, parentNode.Size, facing);
            }

            if (!_pairings.TryGet(ownKind, parentKind, out NodePairingRule rule) || (rule.EnginesOnly && !HasEngine(definition)))
            {
                return new AttachCheck(AttachCompatibility.WrongKind, ownKind, parentKind, ownNode.Size, parentNode.Size, facing);
            }

            if (rule.DiametersMatch && System.Math.Abs(ownNode.Size - parentNode.Size) > _settings.DiameterTolerance)
            {
                return new AttachCheck(AttachCompatibility.WrongDiameter, ownKind, parentKind, ownNode.Size, parentNode.Size, facing);
            }

            if (Occupied(design, parent, parentNode, facing, target, moving) || OwnNodeUsed(design, movingRoot, ownNodeId))
            {
                return new AttachCheck(AttachCompatibility.Occupied, ownKind, parentKind, ownNode.Size, parentNode.Size, facing);
            }

            return new AttachCheck(AttachCompatibility.Ok, ownKind, parentKind, ownNode.Size, parentNode.Size, facing);
        }

        bool Occupied(VehicleDesign design, DesignPart parent, AttachNodeDefinition node, NodeFacing facing, AttachTarget target, HashSet<int> moving)
        {
            bool atDeclared = System.Math.Abs(MathD.WrapPi(target.RadialAngle)) < SameOffset && System.Math.Abs(target.RadialHeight) < SameOffset;
            if (atDeclared && facing == NodeFacing.Opposed && parent.Attachment.IsAttached && parent.Attachment.OwnNodeId == node.Id)
            {
                return true;
            }

            for (int i = 0; i < design.Parts.Count; i++)
            {
                DesignPart other = design.Parts[i];
                DesignAttachment a = other.Attachment;
                if (a.ParentInstanceId != parent.InstanceId || a.ParentNodeId != node.Id || (moving != null && moving.Contains(other.InstanceId))
                    || System.Math.Abs(MathD.WrapPi(a.RadialAngle - target.RadialAngle)) > SameOffset || System.Math.Abs(a.RadialHeight - target.RadialHeight) > SameOffset)
                {
                    continue;
                }

                _parts.TryGet(other.PartId, out PartDefinition otherDefinition);
                AttachNodeDefinition otherNode = null;
                otherDefinition?.TryGetAttachNode(a.OwnNodeId, out otherNode);
                if (AttachmentGeometry.Facing(_kinds, otherNode, node) == facing)
                {
                    return true;
                }
            }

            return false;
        }

        static bool OwnNodeUsed(VehicleDesign design, int movingRoot, string ownNodeId)
        {
            if (movingRoot < 0)
            {
                return false;
            }

            for (int i = 0; i < design.Parts.Count; i++)
            {
                DesignAttachment a = design.Parts[i].Attachment;
                if (a.ParentInstanceId == movingRoot && a.ParentNodeId == ownNodeId && a.RadialAngle == 0 && a.RadialHeight == 0)
                {
                    return true;
                }
            }

            return false;
        }

        static bool HasEngine(PartDefinition definition)
        {
            for (int m = 0; m < definition.Modules.Count; m++)
            {
                if (definition.Modules[m] is EngineModuleDefinition)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Which refusal says most when no node fits (a diameter mismatch leads to the adapter hint).</summary>
        static int Rank(AttachCompatibility compatibility)
        {
            switch (compatibility)
            {
                case AttachCompatibility.Ok: return 7;
                case AttachCompatibility.WrongDiameter: return 6;
                case AttachCompatibility.Occupied: return 5;
                case AttachCompatibility.Cycle: return 4;
                case AttachCompatibility.WrongKind: return 3;
                case AttachCompatibility.UnknownNode: return 2;
                default: return 1;
            }
        }

        static AttachCheck Refuse(AttachCompatibility reason) => new AttachCheck(reason, NodeKind.Other, NodeKind.Other, 0, 0, NodeFacing.Opposed);
    }
}
