using System.Collections.Generic;
using Spatium.Core.Math;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Assembly
{
    /// <summary>
    /// The reference <see cref="IDesignGeometry"/>: each tree (the vehicle from its root, each loose sub-assembly from its
    /// top) placed parents first by <see cref="AttachmentGeometry.Place"/>; the extent from <see cref="IVehicleExtents"/>
    /// over the connected parts. The last two results are reused while the parts' ids, definitions and attachments are unchanged
    /// (a tweakable or staging edit costs nothing here). Linear in the part count (children by <see cref="VehicleDesign.ChildrenOf"/>).
    /// Main thread only: it holds that cache.
    /// </summary>
    public sealed class DesignGeometryService : IDesignGeometry
    {
        readonly IPartCatalog _parts;
        readonly IVehicleExtents _extents;
        readonly NodeKindTable _kinds;
        readonly AssemblySettings _settings;

        // The last two geometries (the edited design and the ghost preview's what-if alternate).
        readonly VehicleDesign[] _designs = new VehicleDesign[2];
        readonly DesignGeometry[] _results = new DesignGeometry[2];
        int _oldest;

        public DesignGeometryService(IPartCatalog parts, IVehicleExtents extents, NodeKindTable kinds, AssemblySettings settings)
        {
            _parts = parts;
            _extents = extents;
            _kinds = kinds;
            _settings = settings;
        }

        public DesignGeometry Derive(VehicleDesign design)
        {
            for (int i = 0; i < _designs.Length; i++)
            {
                if (_results[i] != null && DesignComparison.SameGeometry(_designs[i], design))
                {
                    _designs[i] = design;
                    return _results[i];
                }
            }

            DesignGeometry result = Compute(design);
            _designs[_oldest] = design;
            _results[_oldest] = result;
            _oldest = (_oldest + 1) % _designs.Length;
            return result;
        }

        public void PlaceGhost(VehicleDesign design, string partId, string ownNodeId, AttachTarget target, int rollSteps, out Vector3d position, out QuaternionD rotation)
        {
            DesignGeometry geometry = Derive(design);
            if (!geometry.TryGetPlacement(target.ParentInstanceId, out DerivedPlacement parent) || !design.TryGetPart(target.ParentInstanceId, out DesignPart parentPart)
                || !_parts.TryGet(partId, out PartDefinition definition))
            {
                position = Vector3d.Zero;
                rotation = QuaternionD.Identity;
                return;
            }

            var attachment = new DesignAttachment(target.ParentInstanceId, target.ParentNodeId, ownNodeId, rollSteps, target.RadialAngle, target.RadialHeight);
            AttachmentGeometry.Place(parent.Position, parent.Rotation, _parts.Get(parentPart.PartId), definition, attachment, _kinds, _settings.RollStep,
                out position, out rotation);
        }

        DesignGeometry Compute(VehicleDesign design)
        {
            int n = design.Parts.Count;
            var positions = new Dictionary<int, Vector3d>(n);
            var rotations = new Dictionary<int, QuaternionD>(n);
            var treeRoot = new Dictionary<int, int>(n);
            var order = new List<int>(n);

            // Tops: the root first, then the loose sub-assemblies (and any part whose parent is gone), each at the origin.
            var tops = new List<int>();
            if (design.RootInstanceId >= 0)
            {
                tops.Add(design.RootInstanceId);
            }

            for (int i = 0; i < n; i++)
            {
                DesignPart part = design.Parts[i];
                if (part.InstanceId != design.RootInstanceId && (!part.Attachment.IsAttached || !design.Contains(part.Attachment.ParentInstanceId)))
                {
                    tops.Add(part.InstanceId);
                }
            }

            for (int t = 0; t < tops.Count; t++)
            {
                int top = tops[t];
                positions[top] = Vector3d.Zero;
                rotations[top] = QuaternionD.Identity;
                treeRoot[top] = top;
                int head = order.Count;
                order.Add(top);
                for (; head < order.Count; head++)
                {
                    int parentId = order[head];
                    design.TryGetPart(parentId, out DesignPart parent);
                    PartDefinition parentDefinition = _parts.Get(parent.PartId);
                    IReadOnlyList<DesignPart> children = design.ChildrenOf(parentId);
                    for (int i = 0; i < children.Count; i++)
                    {
                        DesignPart child = children[i];
                        if (positions.ContainsKey(child.InstanceId))
                        {
                            continue;
                        }

                        AttachmentGeometry.Place(positions[parentId], rotations[parentId], parentDefinition, _parts.Get(child.PartId), child.Attachment,
                            _kinds, _settings.RollStep, out Vector3d position, out QuaternionD rotation);
                        positions[child.InstanceId] = position;
                        rotations[child.InstanceId] = rotation;
                        treeRoot[child.InstanceId] = top;
                        order.Add(child.InstanceId);
                    }
                }
            }

            var placements = new DerivedPlacement[n];
            var connected = new List<IPartReader>(n);
            double maxRadius = 0;
            for (int i = 0; i < n; i++)
            {
                DesignPart part = design.Parts[i];
                int id = part.InstanceId;
                // A part on a cycle (only reachable through a corrupted file) is left at its tree's origin.
                Vector3d position = positions.TryGetValue(id, out Vector3d p) ? p : Vector3d.Zero;
                QuaternionD rotation = rotations.TryGetValue(id, out QuaternionD r) ? r : QuaternionD.Identity;
                int root = treeRoot.TryGetValue(id, out int top) ? top : id;
                bool isConnected = design.RootInstanceId >= 0 && root == design.RootInstanceId;
                placements[i] = new DerivedPlacement(id, position, rotation, root, isConnected);
                if (isConnected)
                {
                    connected.Add(new PartState { InstanceId = id, DefinitionId = part.PartId, Position = position, Rotation = rotation });
                    // The stack's outline: a stowed appendage (a folded wing, a leg) adds nothing (PartDefinition.StackRadius).
                    PartDefinition definition = _parts.Get(part.PartId);
                    if (definition.StackRadius > 0)
                    {
                        double radius = System.Math.Sqrt(position.X * position.X + position.Y * position.Y) + definition.StackRadius;
                        maxRadius = System.Math.Max(maxRadius, radius);
                    }
                }
            }

            double datum = 0, highest = 0;
            if (connected.Count > 0)
            {
                datum = _extents.LowestPoint(connected, Vector3d.UnitZ);
                highest = -_extents.LowestPoint(connected, -Vector3d.UnitZ);
            }

            return new DesignGeometry(placements, Nodes(design, placements), datum, highest, 2 * maxRadius);
        }

        List<DesignNode> Nodes(VehicleDesign design, DerivedPlacement[] placements)
        {
            var nodes = new List<DesignNode>();
            for (int pass = 0; pass < 2; pass++)
            {
                for (int i = 0; i < design.Parts.Count; i++)
                {
                    if (placements[i].IsConnected != (pass == 0))
                    {
                        continue;
                    }

                    DesignPart part = design.Parts[i];
                    PartDefinition definition = _parts.Get(part.PartId);
                    IReadOnlyList<DesignPart> children = design.ChildrenOf(part.InstanceId);
                    for (int k = 0; k < definition.AttachNodes.Count; k++)
                    {
                        AttachNodeDefinition node = definition.AttachNodes[k];
                        int opposed = -1, shared = -1;
                        for (int c = 0; c < children.Count; c++)
                        {
                            DesignAttachment a = children[c].Attachment;
                            if (a.ParentNodeId != node.Id || a.RadialAngle != 0 || a.RadialHeight != 0)
                            {
                                continue;
                            }

                            _parts.Get(children[c].PartId).TryGetAttachNode(a.OwnNodeId, out AttachNodeDefinition own);
                            if (AttachmentGeometry.Facing(_kinds, own, node) == NodeFacing.SharedPlane)
                            {
                                shared = children[c].InstanceId;
                            }
                            else
                            {
                                opposed = children[c].InstanceId;
                            }
                        }

                        int ownLink = part.Attachment.IsAttached && part.Attachment.OwnNodeId == node.Id ? part.Attachment.ParentInstanceId : -1;
                        nodes.Add(new DesignNode(part.InstanceId, node.Id, _kinds.KindOf(node), node.Size,
                            placements[i].Position + placements[i].Rotation.Rotate(node.Position), placements[i].Rotation.Rotate(node.Direction),
                            opposed, shared, ownLink));
                    }
                }
            }

            return nodes;
        }
    }
}
