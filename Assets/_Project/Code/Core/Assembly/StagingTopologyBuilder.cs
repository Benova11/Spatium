using System.Collections.Generic;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Assembly
{
    /// <summary>
    /// The reference <see cref="IStagingTopologyBuilder"/>. A firing part's cut follows the flight's section rule
    /// (<see cref="VehicleTopology"/>): a decoupler that stays with its child cuts its link to its parent, one that stays with
    /// its parent cuts the links to its children; a fairing without a decoupler cuts its link to its parent. Segments are the
    /// connected parts joined by uncut links; the far side of a cut is the side away from the command part.
    /// </summary>
    public sealed class StagingTopologyBuilder : IStagingTopologyBuilder
    {
        readonly IPartCatalog _parts;
        readonly IStageActionTable _actions;
        readonly NodeKindTable _kinds;

        public StagingTopologyBuilder(IPartCatalog parts, IStageActionTable actions, NodeKindTable kinds)
        {
            _parts = parts;
            _actions = actions;
            _kinds = kinds;
        }

        public StagingTopology Build(VehicleDesign design)
        {
            var parts = new List<int>();
            var actions = new Dictionary<int, StageAction>();
            for (int i = 0; i < design.Parts.Count; i++)
            {
                int id = design.Parts[i].InstanceId;
                if (design.IsConnected(id))
                {
                    parts.Add(id);
                    actions[id] = _actions.ActionOf(design, id);
                }
            }

            var depth = new Dictionary<int, int>();
            var segment = new Dictionary<int, int>();
            if (parts.Count == 0)
            {
                return new StagingTopology(parts, -1, depth, segment, 0, null, actions);
            }

            // Undirected tree over the connected parts.
            var neighbours = new Dictionary<int, List<int>>();
            for (int i = 0; i < parts.Count; i++)
            {
                neighbours[parts[i]] = new List<int>();
            }

            for (int i = 0; i < parts.Count; i++)
            {
                design.TryGetPart(parts[i], out DesignPart part);
                if (part.Attachment.IsAttached && neighbours.ContainsKey(part.Attachment.ParentInstanceId))
                {
                    neighbours[parts[i]].Add(part.Attachment.ParentInstanceId);
                    neighbours[part.Attachment.ParentInstanceId].Add(parts[i]);
                }
            }

            int command = CommandPart(design, parts);
            var toward = new Dictionary<int, int> { [command] = -1 };
            depth[command] = 0;
            var queue = new List<int> { command };
            for (int head = 0; head < queue.Count; head++)
            {
                int at = queue[head];
                List<int> next = neighbours[at];
                for (int k = 0; k < next.Count; k++)
                {
                    if (!depth.ContainsKey(next[k]))
                    {
                        depth[next[k]] = depth[at] + 1;
                        toward[next[k]] = at;
                        queue.Add(next[k]);
                    }
                }
            }

            // Cut links: (firing part, neighbour).
            var cutLinks = new List<KeyValuePair<int, int>>();
            for (int i = 0; i < parts.Count; i++)
            {
                StageAction action = actions[parts[i]];
                if (action != StageAction.Separate && action != StageAction.Jettison)
                {
                    continue;
                }

                design.TryGetPart(parts[i], out DesignPart part);
                if (StaysWithParent(part))
                {
                    List<DesignPart> children = Connected(design.ChildrenOf(part.InstanceId), neighbours);
                    for (int c = 0; c < children.Count; c++)
                    {
                        cutLinks.Add(new KeyValuePair<int, int>(part.InstanceId, children[c].InstanceId));
                    }
                }
                else if (part.Attachment.IsAttached && neighbours.ContainsKey(part.Attachment.ParentInstanceId))
                {
                    cutLinks.Add(new KeyValuePair<int, int>(part.InstanceId, part.Attachment.ParentInstanceId));
                }
            }

            // Segments: flood over uncut links, starting from the command part so its segment is 0.
            int segments = 0;
            var order = new List<int>(queue);
            for (int i = 0; i < order.Count; i++)
            {
                if (segment.ContainsKey(order[i]))
                {
                    continue;
                }

                int index = segments++;
                var flood = new List<int> { order[i] };
                segment[order[i]] = index;
                for (int head = 0; head < flood.Count; head++)
                {
                    List<int> next = neighbours[flood[head]];
                    for (int k = 0; k < next.Count; k++)
                    {
                        if (!segment.ContainsKey(next[k]) && !IsCut(cutLinks, flood[head], next[k]))
                        {
                            segment[next[k]] = index;
                            flood.Add(next[k]);
                        }
                    }
                }
            }

            var cuts = new List<StagingCut>(cutLinks.Count);
            for (int c = 0; c < cutLinks.Count; c++)
            {
                int firing = cutLinks[c].Key, neighbour = cutLinks[c].Value;
                bool firingIsFar = toward[firing] == neighbour;
                int far = firingIsFar ? firing : neighbour, near = firingIsFar ? neighbour : firing;
                var farParts = new HashSet<int> { far };
                var flood = new List<int> { far };
                for (int head = 0; head < flood.Count; head++)
                {
                    List<int> next = neighbours[flood[head]];
                    for (int k = 0; k < next.Count; k++)
                    {
                        if (next[k] != near && farParts.Add(next[k]))
                        {
                            flood.Add(next[k]);
                        }
                    }
                }

                cuts.Add(new StagingCut(firing, neighbour, segment[near], segment[far], IsRadial(design, firing, neighbour), actions[firing], depth[firing], farParts));
            }

            return new StagingTopology(parts, command, depth, segment, segments, cuts, actions);
        }

        int CommandPart(VehicleDesign design, List<int> parts)
        {
            int best = -1, priority = int.MinValue;
            for (int i = 0; i < parts.Count; i++)
            {
                design.TryGetPart(parts[i], out DesignPart part);
                if (!_parts.TryGet(part.PartId, out PartDefinition definition))
                {
                    continue;
                }

                for (int m = 0; m < definition.Modules.Count; m++)
                {
                    if (definition.Modules[m] is CommandModuleDefinition command && command.ControlPriority > priority)
                    {
                        priority = command.ControlPriority;
                        best = parts[i];
                    }
                }
            }

            return best >= 0 ? best : design.RootInstanceId;
        }

        bool StaysWithParent(DesignPart part)
        {
            if (!_parts.TryGet(part.PartId, out PartDefinition definition))
            {
                return false;
            }

            for (int m = 0; m < definition.Modules.Count; m++)
            {
                if (definition.Modules[m] is DecouplerModuleDefinition decoupler)
                {
                    return decoupler.StaysWith == DecouplerSide.Parent;
                }
            }

            return false;
        }

        bool IsRadial(VehicleDesign design, int a, int b)
        {
            design.TryGetPart(a, out DesignPart pa);
            design.TryGetPart(b, out DesignPart pb);
            DesignPart child = pa.Attachment.ParentInstanceId == b ? pa : pb;
            return _kinds.KindOf(child.Attachment.OwnNodeId) == NodeKind.Radial || _kinds.KindOf(child.Attachment.ParentNodeId) == NodeKind.Radial;
        }

        static List<DesignPart> Connected(IReadOnlyList<DesignPart> candidates, Dictionary<int, List<int>> neighbours)
        {
            var list = new List<DesignPart>(candidates.Count);
            for (int i = 0; i < candidates.Count; i++)
            {
                if (neighbours.ContainsKey(candidates[i].InstanceId))
                {
                    list.Add(candidates[i]);
                }
            }

            return list;
        }

        static bool IsCut(List<KeyValuePair<int, int>> cuts, int a, int b)
        {
            for (int i = 0; i < cuts.Count; i++)
            {
                if ((cuts[i].Key == a && cuts[i].Value == b) || (cuts[i].Key == b && cuts[i].Value == a))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
