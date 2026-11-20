using System.Collections.Generic;
using Spatium.Core.Math;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Assembly
{
    /// <summary>
    /// Finds the symmetry groups a blueprint does not store (pure function; <see cref="DesignBlueprintConverter"/> runs it when
    /// a blueprint opens as a design), as the editor would have made them:
    /// <list type="bullet">
    /// <item><b>Engine ring:</b> two or more of the same engine on one mount's engine nodes of one ring (the mount's
    /// <see cref="ISymmetryPlanner.EngineRing"/>) — the editor's cluster fill.</item>
    /// <item><b>Radial set:</b> n ∈ {2, 3, 4, 6, 8} of the same part on one parent's radial nodes, with the same own node, roll
    /// and height, at exactly the positions <see cref="ISymmetryPlanner.Plan"/> gives the first of them for n (evenly spaced).</item>
    /// </list>
    /// Each member's sub-assembly joins in as the editor's symmetric attach makes it: when every member carries the same parts
    /// in the same order, the k-th part of each shares a group. Parents are visited from the root down; a part already grouped
    /// is left as it is.
    /// </summary>
    public static class BlueprintSymmetry
    {
        /// <summary>Radial positions and heights match within this (rad, m).</summary>
        const double Tolerance = 1e-3;

        static readonly int[] RadialCounts = { 2, 3, 4, 6, 8 };

        /// <summary><paramref name="design"/>'s parts with their recognised symmetry groups (1, 2, … in tree order).</summary>
        public static List<DesignPart> Recognise(VehicleDesign design, IPartCatalog parts, NodeKindTable kinds, ISymmetryPlanner planner)
        {
            var group = new Dictionary<int, int>();
            int next = 1;
            if (design.RootInstanceId >= 0)
            {
                var order = new List<int> { design.RootInstanceId };
                var ring = new List<string>();
                var targets = new List<AttachTarget>();
                for (int head = 0; head < order.Count; head++)
                {
                    int parentId = order[head];
                    IReadOnlyList<DesignPart> children = design.ChildrenOf(parentId);
                    for (int c = 0; c < children.Count; c++)
                    {
                        order.Add(children[c].InstanceId);
                    }

                    if (!design.TryGetPart(parentId, out DesignPart parent) || !parts.TryGet(parent.PartId, out PartDefinition parentDefinition))
                    {
                        continue;
                    }

                    for (int c = 0; c < children.Count; c++)
                    {
                        DesignPart child = children[c];
                        if (group.ContainsKey(child.InstanceId)
                            || !parentDefinition.TryGetAttachNode(child.Attachment.ParentNodeId, out AttachNodeDefinition node))
                        {
                            continue;
                        }

                        NodeKind kind = kinds.KindOf(node);
                        List<DesignPart> members = kind == NodeKind.Engine ? EngineRing(planner, parent, child, children, group, ring)
                            : kind == NodeKind.Radial ? RadialSet(design, planner, parentDefinition, kinds, child, children, group, targets)
                            : null;
                        if (members != null && members.Count >= 2)
                        {
                            next = Assign(design, members, next, group);
                        }
                    }
                }
            }

            var result = new List<DesignPart>(design.Parts.Count);
            for (int i = 0; i < design.Parts.Count; i++)
            {
                DesignPart part = design.Parts[i];
                result.Add(group.TryGetValue(part.InstanceId, out int g) ? part.WithSymmetryGroup(g) : part);
            }

            return result;
        }

        static List<DesignPart> EngineRing(ISymmetryPlanner planner, DesignPart mount, DesignPart picked, IReadOnlyList<DesignPart> children,
            Dictionary<int, int> group, List<string> ring)
        {
            if (!planner.EngineRing(mount.PartId, picked.Attachment.ParentNodeId, ring))
            {
                return null;
            }

            var members = new List<DesignPart>();
            for (int c = 0; c < children.Count; c++)
            {
                DesignPart other = children[c];
                if (!group.ContainsKey(other.InstanceId) && other.PartId == picked.PartId && ring.Contains(other.Attachment.ParentNodeId)
                    && other.Attachment.OwnNodeId == picked.Attachment.OwnNodeId && other.Attachment.RollSteps == picked.Attachment.RollSteps)
                {
                    members.Add(other);
                }
            }

            return members;
        }

        static List<DesignPart> RadialSet(VehicleDesign design, ISymmetryPlanner planner, PartDefinition parent, NodeKindTable kinds, DesignPart picked,
            IReadOnlyList<DesignPart> children, Dictionary<int, int> group, List<AttachTarget> targets)
        {
            double height = Height(parent, picked.Attachment);
            var candidates = new List<DesignPart>();
            for (int c = 0; c < children.Count; c++)
            {
                DesignPart other = children[c];
                DesignAttachment a = other.Attachment;
                if (!group.ContainsKey(other.InstanceId) && other.PartId == picked.PartId && a.OwnNodeId == picked.Attachment.OwnNodeId
                    && a.RollSteps == picked.Attachment.RollSteps && parent.TryGetAttachNode(a.ParentNodeId, out AttachNodeDefinition node)
                    && kinds.KindOf(node) == NodeKind.Radial && System.Math.Abs(Height(parent, a) - height) <= Tolerance)
                {
                    candidates.Add(other);
                }
            }

            if (System.Array.IndexOf(RadialCounts, candidates.Count) < 0)
            {
                return null;
            }

            DesignPart first = candidates[0];
            var target = new AttachTarget(first.Attachment.ParentInstanceId, first.Attachment.ParentNodeId, first.Attachment.RadialAngle,
                first.Attachment.RadialHeight);
            if (planner.Plan(design, target, candidates.Count, targets) != EditRefusal.None)
            {
                return null;
            }

            var ordered = new List<DesignPart> { first };
            var used = new HashSet<int> { first.InstanceId };
            for (int j = 1; j < targets.Count; j++)
            {
                DesignPart match = null;
                for (int c = 0; c < candidates.Count && match == null; c++)
                {
                    DesignAttachment a = candidates[c].Attachment;
                    if (!used.Contains(candidates[c].InstanceId) && a.ParentNodeId == targets[j].ParentNodeId
                        && System.Math.Abs(MathD.WrapPi(a.RadialAngle - targets[j].RadialAngle)) <= Tolerance
                        && System.Math.Abs(a.RadialHeight - targets[j].RadialHeight) <= Tolerance)
                    {
                        match = candidates[c];
                    }
                }

                if (match == null)
                {
                    return null;
                }

                used.Add(match.InstanceId);
                ordered.Add(match);
            }

            return ordered;
        }

        /// <summary>The attachment's height on the parent: its node's Z plus the radial shift, m.</summary>
        static double Height(PartDefinition parent, DesignAttachment attachment) =>
            (parent.TryGetAttachNode(attachment.ParentNodeId, out AttachNodeDefinition node) ? node.Position.Z : 0) + attachment.RadialHeight;

        /// <summary>Groups the members, and their sub-assemblies part by part when they match; returns the next free group id.</summary>
        static int Assign(VehicleDesign design, List<DesignPart> members, int next, Dictionary<int, int> group)
        {
            var subs = new List<IReadOnlyList<int>>(members.Count);
            bool same = true;
            for (int m = 0; m < members.Count; m++)
            {
                IReadOnlyList<int> sub = design.SubAssembly(members[m].InstanceId);
                subs.Add(sub);
                same &= sub.Count == subs[0].Count && SamePartIds(design, sub, subs[0]);
            }

            int length = same ? subs[0].Count : 1;
            for (int m = 0; m < members.Count; m++)
            {
                for (int k = 0; k < length; k++)
                {
                    group[subs[m][k]] = next + k;
                }
            }

            return next + length;
        }

        static bool SamePartIds(VehicleDesign design, IReadOnlyList<int> a, IReadOnlyList<int> b)
        {
            for (int k = 0; k < a.Count; k++)
            {
                design.TryGetPart(a[k], out DesignPart pa);
                design.TryGetPart(b[k], out DesignPart pb);
                if (pa.PartId != pb.PartId)
                {
                    return false;
                }
            }

            return true;
        }
    }
}
