using System.Collections.Generic;
using Spatium.Core.Math;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Assembly
{
    /// <summary>
    /// The reference <see cref="IDesignOperations"/>. Symmetry positions: copy j of n sits at the picked radial node turned
    /// by j·360°/n about the parent's +Z; where the parent declares a radial node there (same height and direction within
    /// <see cref="AssemblySettings.NodeMatchTolerance"/>) the copy takes that node, else the picked node with that turn —
    /// so a part with one radial node gets copies rotated about its axis, a tank with a radial ring gets its declared
    /// nodes. Re-rooting reverses the attachments along the path to the new root (the roll that keeps every part where it
    /// was); it is refused across an attachment with a radial offset, which cannot be reversed.
    /// </summary>
    public sealed class DesignOperations : IDesignOperations
    {
        static readonly int[] SymmetryCounts = { 1, 2, 3, 4, 6, 8 };
        const double RingTolerance = 0.01;

        readonly IPartCatalog _parts;
        readonly IAttachmentRules _rules;
        readonly IStagingOperations _staging;
        readonly NodeKindTable _kinds;
        readonly AssemblySettings _settings;

        public DesignOperations(IPartCatalog parts, IAttachmentRules rules, IStagingOperations staging, NodeKindTable kinds, AssemblySettings settings)
        {
            _parts = parts;
            _rules = rules;
            _staging = staging;
            _kinds = kinds;
            _settings = settings;
        }

        public DesignEdit AddRoot(VehicleDesign design, string partId)
        {
            if (design.RootInstanceId >= 0)
            {
                return Refused(design, EditRefusal.RootExists);
            }

            if (!_parts.TryGet(partId, out _))
            {
                return Refused(design, EditRefusal.UnknownPart);
            }

            var parts = new List<DesignPart>(design.Parts);
            int id = design.NextInstanceId;
            parts.Add(new DesignPart(id, partId, DesignAttachment.None, PartTweaks.Default, 0));
            return Commit(design, parts, id, id + 1, design.NextSymmetryGroup, new[] { id });
        }

        public DesignEdit AddPart(VehicleDesign design, string partId, string ownNodeId, AttachTarget target, int symmetry)
        {
            if (!_parts.TryGet(partId, out _))
            {
                return Refused(design, EditRefusal.UnknownPart);
            }

            if (!Plan(design, target, symmetry, out List<AttachTarget> targets, out DesignEdit refused))
            {
                return refused;
            }

            for (int j = 0; j < targets.Count; j++)
            {
                AttachCheck check = _rules.CheckPart(design, partId, ownNodeId, targets[j]);
                if (!check.IsOk)
                {
                    return Refused(design, j == 0 ? Map(check.Compatibility) : EditRefusal.SymmetryPositionOccupied, check);
                }
            }

            if (design.IsConnected(target.ParentInstanceId) && design.ConnectedPartCount + targets.Count > _settings.PartLimit)
            {
                return Refused(design, EditRefusal.PartLimitReached);
            }

            var parts = new List<DesignPart>(design.Parts);
            var created = new List<int>(targets.Count);
            int group = targets.Count > 1 ? design.NextSymmetryGroup : 0;
            int next = design.NextInstanceId;
            for (int j = 0; j < targets.Count; j++)
            {
                AttachTarget t = targets[j];
                parts.Add(new DesignPart(next, partId, new DesignAttachment(t.ParentInstanceId, t.ParentNodeId, ownNodeId, 0, t.RadialAngle, t.RadialHeight),
                    PartTweaks.Default, group));
                created.Add(next++);
            }

            return Commit(design, parts, design.RootInstanceId, next, design.NextSymmetryGroup + (group != 0 ? 1 : 0), created);
        }

        public DesignEdit AddLoose(VehicleDesign design, string partId)
        {
            if (!_parts.TryGet(partId, out _))
            {
                return Refused(design, EditRefusal.UnknownPart);
            }

            var parts = new List<DesignPart>(design.Parts);
            int id = design.NextInstanceId;
            parts.Add(new DesignPart(id, partId, DesignAttachment.None, PartTweaks.Default, 0));
            return Commit(design, parts, design.RootInstanceId, id + 1, design.NextSymmetryGroup, new[] { id });
        }

        public DesignEdit FillEngineCluster(VehicleDesign design, string enginePartId, int mountInstanceId, string engineNodeId)
        {
            if (!_parts.TryGet(enginePartId, out _))
            {
                return Refused(design, EditRefusal.UnknownPart);
            }

            if (!design.TryGetPart(mountInstanceId, out DesignPart mount))
            {
                return Refused(design, EditRefusal.UnknownInstance);
            }

            PartDefinition mountDefinition = _parts.Get(mount.PartId);
            if (!mountDefinition.TryGetAttachNode(engineNodeId, out AttachNodeDefinition picked) || _kinds.KindOf(picked) != NodeKind.Engine)
            {
                return Refused(design, EditRefusal.NoFreeEnginePosition);
            }

            double ring = AxisDistance(picked.Position);
            var parts = new List<DesignPart>(design.Parts);
            var created = new List<int>();
            int next = design.NextInstanceId;
            AttachCheck pickedCheck = default;
            for (int k = 0; k < mountDefinition.AttachNodes.Count; k++)
            {
                AttachNodeDefinition node = mountDefinition.AttachNodes[k];
                if (_kinds.KindOf(node) != NodeKind.Engine || System.Math.Abs(AxisDistance(node.Position) - ring) > RingTolerance)
                {
                    continue;
                }

                var target = new AttachTarget(mountInstanceId, node.Id);
                bool fits = _rules.TryFindOwnNode(design, enginePartId, target, out string ownNodeId, out AttachCheck check);
                if (node.Id == engineNodeId)
                {
                    pickedCheck = check;
                }

                if (fits)
                {
                    parts.Add(new DesignPart(next, enginePartId, new DesignAttachment(mountInstanceId, node.Id, ownNodeId, 0, 0, 0), PartTweaks.Default, 0));
                    created.Add(next++);
                }
            }

            if (created.Count == 0)
            {
                return pickedCheck.Compatibility == AttachCompatibility.Ok || pickedCheck.Compatibility == AttachCompatibility.Occupied
                    ? Refused(design, EditRefusal.NoFreeEnginePosition, pickedCheck)
                    : Refused(design, Map(pickedCheck.Compatibility), pickedCheck);
            }

            if (design.IsConnected(mountInstanceId) && design.ConnectedPartCount + created.Count > _settings.PartLimit)
            {
                return Refused(design, EditRefusal.PartLimitReached);
            }

            int group = 0;
            if (created.Count > 1)
            {
                group = design.NextSymmetryGroup;
                for (int i = 0; i < parts.Count; i++)
                {
                    if (created.Contains(parts[i].InstanceId))
                    {
                        parts[i] = parts[i].WithSymmetryGroup(group);
                    }
                }
            }

            return Commit(design, parts, design.RootInstanceId, next, design.NextSymmetryGroup + (group != 0 ? 1 : 0), created);
        }

        public DesignEdit Attach(VehicleDesign design, int subAssemblyRoot, string ownNodeId, AttachTarget target, int symmetry)
        {
            if (!design.TryGetPart(subAssemblyRoot, out DesignPart top))
            {
                return Refused(design, EditRefusal.UnknownInstance);
            }

            if (subAssemblyRoot == design.RootInstanceId)
            {
                return Refused(design, EditRefusal.WouldCreateCycle);
            }

            if (!Plan(design, target, symmetry, out List<AttachTarget> targets, out DesignEdit refused))
            {
                return refused;
            }

            AttachCheck check = _rules.CheckSubAssembly(design, subAssemblyRoot, ownNodeId, target);
            if (!check.IsOk)
            {
                return Refused(design, Map(check.Compatibility), check);
            }

            for (int j = 1; j < targets.Count; j++)
            {
                AttachCheck copyCheck = _rules.CheckPart(design, top.PartId, ownNodeId, targets[j]);
                if (!copyCheck.IsOk)
                {
                    return Refused(design, EditRefusal.SymmetryPositionOccupied, copyCheck);
                }
            }

            IReadOnlyList<int> sub = design.SubAssembly(subAssemblyRoot);
            if (design.IsConnected(target.ParentInstanceId))
            {
                int added = (design.IsConnected(subAssemblyRoot) ? 0 : sub.Count) + (targets.Count - 1) * sub.Count;
                if (design.ConnectedPartCount + added > _settings.PartLimit)
                {
                    return Refused(design, EditRefusal.PartLimitReached);
                }
            }

            Dictionary<int, DesignPart> map = ById(design);
            int groupBase = targets.Count > 1 ? design.NextSymmetryGroup : 0;
            map[subAssemblyRoot] = top.WithAttachment(new DesignAttachment(target.ParentInstanceId, target.ParentNodeId, ownNodeId, 0, target.RadialAngle, target.RadialHeight));
            if (groupBase != 0)
            {
                for (int i = 0; i < sub.Count; i++)
                {
                    map[sub[i]] = map[sub[i]].WithSymmetryGroup(groupBase + i);
                }
            }

            var created = new List<int>();
            int next = design.NextInstanceId;
            for (int j = 1; j < targets.Count; j++)
            {
                AttachTarget t = targets[j];
                var copyTop = new DesignAttachment(t.ParentInstanceId, t.ParentNodeId, ownNodeId, 0, t.RadialAngle, t.RadialHeight);
                next = Copy(map, sub, next, copyTop, groupBase, created);
            }

            var parts = new List<DesignPart>(map.Values);
            return Commit(design, parts, design.RootInstanceId, next, design.NextSymmetryGroup + (groupBase != 0 ? sub.Count : 0), created);
        }

        public DesignEdit Detach(VehicleDesign design, int instanceId, EditScope scope)
        {
            if (!design.TryGetPart(instanceId, out DesignPart part))
            {
                return Refused(design, EditRefusal.UnknownInstance);
            }

            if (!part.Attachment.IsAttached)
            {
                return Refused(design, EditRefusal.NotAttached);
            }

            Dictionary<int, DesignPart> map = ById(design);
            List<int> set = Scope(design, instanceId, scope);
            for (int i = 0; i < set.Count; i++)
            {
                DesignPart member = map[set[i]];
                if (member.Attachment.IsAttached)
                {
                    member = member.WithAttachment(DesignAttachment.None);
                    map[set[i]] = scope == EditScope.ThisPart ? member.WithSymmetryGroup(0) : member;
                }
            }

            return Commit(design, new List<DesignPart>(map.Values), design.RootInstanceId, 0, 0, set);
        }

        public DesignEdit DeletePart(VehicleDesign design, int instanceId, EditScope scope)
        {
            if (!design.Contains(instanceId))
            {
                return Refused(design, EditRefusal.UnknownInstance);
            }

            var removed = new HashSet<int>(Scope(design, instanceId, scope));
            var parts = new List<DesignPart>(design.Parts.Count);
            for (int i = 0; i < design.Parts.Count; i++)
            {
                DesignPart part = design.Parts[i];
                if (removed.Contains(part.InstanceId))
                {
                    continue;
                }

                // Children of a deleted part become loose sub-assemblies.
                parts.Add(removed.Contains(part.Attachment.ParentInstanceId) ? part.WithAttachment(DesignAttachment.None) : part);
            }

            int root = removed.Contains(design.RootInstanceId) ? -1 : design.RootInstanceId;
            return Commit(design, parts, root, 0, 0, Sorted(removed));
        }

        public DesignEdit DeleteSubAssembly(VehicleDesign design, int instanceId, EditScope scope)
        {
            if (!design.Contains(instanceId))
            {
                return Refused(design, EditRefusal.UnknownInstance);
            }

            var removed = new HashSet<int>();
            List<int> set = Scope(design, instanceId, scope);
            for (int i = 0; i < set.Count; i++)
            {
                removed.UnionWith(design.SubAssembly(set[i]));
            }

            return Remove(design, removed);
        }

        public DesignEdit DeleteLoose(VehicleDesign design)
        {
            var removed = new HashSet<int>();
            for (int i = 0; i < design.Parts.Count; i++)
            {
                if (!design.IsConnected(design.Parts[i].InstanceId))
                {
                    removed.Add(design.Parts[i].InstanceId);
                }
            }

            return removed.Count == 0 ? Refused(design, EditRefusal.NoChange) : Remove(design, removed);
        }

        public DesignEdit Duplicate(VehicleDesign design, int instanceId)
        {
            if (!design.Contains(instanceId))
            {
                return Refused(design, EditRefusal.UnknownInstance);
            }

            Dictionary<int, DesignPart> map = ById(design);
            IReadOnlyList<int> sub = design.SubAssembly(instanceId);
            var created = new List<int>();
            int next = Copy(map, sub, design.NextInstanceId, DesignAttachment.None, 0, created);
            return Commit(design, new List<DesignPart>(map.Values), design.RootInstanceId, next, 0, created);
        }

        public DesignEdit Rotate(VehicleDesign design, int instanceId, int steps, EditScope scope)
        {
            if (!design.TryGetPart(instanceId, out DesignPart part))
            {
                return Refused(design, EditRefusal.UnknownInstance);
            }

            if (!part.Attachment.IsAttached)
            {
                return Refused(design, EditRefusal.NotAttached);
            }

            int turn = StepsPerTurn();
            if (((steps % turn) + turn) % turn == 0)
            {
                return Refused(design, EditRefusal.NoChange);
            }

            Dictionary<int, DesignPart> map = ById(design);
            List<int> set = Scope(design, instanceId, scope);
            for (int i = 0; i < set.Count; i++)
            {
                DesignPart member = map[set[i]];
                if (member.Attachment.IsAttached)
                {
                    int roll = (((member.Attachment.RollSteps + steps) % turn) + turn) % turn;
                    map[set[i]] = member.WithAttachment(member.Attachment.WithRoll(roll));
                }
            }

            return Commit(design, new List<DesignPart>(map.Values), design.RootInstanceId, 0, 0, set);
        }

        public DesignEdit MakeRoot(VehicleDesign design, int instanceId)
        {
            if (!design.TryGetPart(instanceId, out DesignPart part))
            {
                return Refused(design, EditRefusal.UnknownInstance);
            }

            if (instanceId == design.RootInstanceId)
            {
                return Refused(design, EditRefusal.AlreadyRoot);
            }

            Dictionary<int, DesignPart> map = ById(design);
            if (design.RootInstanceId < 0 && !part.Attachment.IsAttached)
            {
                return Commit(design, new List<DesignPart>(map.Values), instanceId, 0, 0, new[] { instanceId });
            }

            if (!design.IsConnected(instanceId))
            {
                return Refused(design, EditRefusal.AlreadyRoot);
            }

            // The path from the new root up to the old one; each link reversed.
            var path = new List<int> { instanceId };
            while (path[path.Count - 1] != design.RootInstanceId)
            {
                design.TryGetPart(path[path.Count - 1], out DesignPart at);
                if (at.Attachment.RadialAngle != 0 || at.Attachment.RadialHeight != 0)
                {
                    return Refused(design, EditRefusal.InvalidValue);
                }

                path.Add(at.Attachment.ParentInstanceId);
            }

            for (int i = 0; i < path.Count - 1; i++)
            {
                // The original links: the map already holds reversed ones for the parts below.
                design.TryGetPart(path[i], out DesignPart child);
                design.TryGetPart(path[i + 1], out DesignPart parent);
                map[parent.InstanceId] = map[parent.InstanceId].WithAttachment(Reverse(child, parent));
            }

            map[instanceId] = map[instanceId].WithAttachment(DesignAttachment.None);
            return Commit(design, new List<DesignPart>(map.Values), instanceId, 0, 0, path);
        }

        public DesignEdit BreakSymmetry(VehicleDesign design, int instanceId)
        {
            if (!design.TryGetPart(instanceId, out DesignPart part))
            {
                return Refused(design, EditRefusal.UnknownInstance);
            }

            if (part.SymmetryGroup == 0)
            {
                return Refused(design, EditRefusal.NoChange);
            }

            Dictionary<int, DesignPart> map = ById(design);
            map[instanceId] = part.WithSymmetryGroup(0);
            return Commit(design, new List<DesignPart>(map.Values), design.RootInstanceId, 0, 0, new[] { instanceId });
        }

        public DesignEdit SetFill(VehicleDesign design, int instanceId, ResourceId resource, double fraction, EditScope scope)
        {
            if (!design.TryGetPart(instanceId, out DesignPart part))
            {
                return Refused(design, EditRefusal.UnknownInstance);
            }

            if (!(fraction >= 0 && fraction <= 1) || !HasTank(part, resource))
            {
                return Refused(design, EditRefusal.InvalidValue);
            }

            return Tweak(design, instanceId, scope, p => HasTank(p, resource) ? p.Tweaks.WithFill(resource, fraction) : p.Tweaks);
        }

        public DesignEdit SetThrustLimit(VehicleDesign design, int instanceId, double limit, EditScope scope)
        {
            if (!design.TryGetPart(instanceId, out DesignPart part))
            {
                return Refused(design, EditRefusal.UnknownInstance);
            }

            if (!(MinThrottle(part) is double minimum) || !(limit >= minimum - 1e-12 && limit <= 1))
            {
                return Refused(design, EditRefusal.InvalidValue);
            }

            return Tweak(design, instanceId, scope, p => MinThrottle(p) is double m && limit >= m - 1e-12 ? p.Tweaks.WithThrustLimit(limit) : p.Tweaks);
        }

        public DesignEdit SetPreviewDeployed(VehicleDesign design, int instanceId, bool deployed, EditScope scope)
        {
            if (!design.Contains(instanceId))
            {
                return Refused(design, EditRefusal.UnknownInstance);
            }

            return Tweak(design, instanceId, scope, p => p.Tweaks.WithPreviewDeployed(deployed));
        }

        public DesignEdit Rename(VehicleDesign design, string name)
        {
            string trimmed = name?.Trim() ?? string.Empty;
            if (trimmed.Length < 1 || trimmed.Length > 48)
            {
                return Refused(design, EditRefusal.InvalidValue);
            }

            return trimmed == design.Name ? Refused(design, EditRefusal.NoChange) : new DesignEdit(design.WithName(trimmed), EditResult.Applied(null));
        }

        // ---- helpers ------------------------------------------------------------------------------------------------

        /// <summary>The symmetry positions for <paramref name="target"/> (the target itself first).</summary>
        bool Plan(VehicleDesign design, AttachTarget target, int symmetry, out List<AttachTarget> targets, out DesignEdit refused)
        {
            targets = new List<AttachTarget> { target };
            refused = default;
            if (System.Array.IndexOf(SymmetryCounts, symmetry) < 0)
            {
                refused = Refused(design, EditRefusal.InvalidSymmetry);
                return false;
            }

            if (symmetry == 1)
            {
                return true;
            }

            if (!design.TryGetPart(target.ParentInstanceId, out DesignPart parent))
            {
                refused = Refused(design, EditRefusal.UnknownInstance);
                return false;
            }

            PartDefinition definition = _parts.Get(parent.PartId);
            if (!definition.TryGetAttachNode(target.ParentNodeId, out AttachNodeDefinition node) || _kinds.KindOf(node) != NodeKind.Radial)
            {
                refused = Refused(design, EditRefusal.InvalidSymmetry);
                return false;
            }

            for (int j = 1; j < symmetry; j++)
            {
                double angle = target.RadialAngle + j * MathD.TwoPi / symmetry;
                QuaternionD turn = QuaternionD.AxisAngle(Vector3d.UnitZ, angle);
                Vector3d position = turn.Rotate(node.Position), direction = turn.Rotate(node.Direction);
                string declared = null;
                for (int k = 0; k < definition.AttachNodes.Count && declared == null; k++)
                {
                    AttachNodeDefinition candidate = definition.AttachNodes[k];
                    if (_kinds.KindOf(candidate) == NodeKind.Radial && Vector3d.Distance(candidate.Position, position) <= _settings.NodeMatchTolerance
                        && Vector3d.Dot(candidate.Direction, direction) > 0.999)
                    {
                        declared = candidate.Id;
                    }
                }

                targets.Add(declared != null
                    ? new AttachTarget(target.ParentInstanceId, declared, 0, target.RadialHeight)
                    : new AttachTarget(target.ParentInstanceId, node.Id, MathD.WrapPi(angle), target.RadialHeight));
            }

            return true;
        }

        /// <summary>The link of <paramref name="parent"/> hanging from <paramref name="child"/> that keeps both where they are.</summary>
        DesignAttachment Reverse(DesignPart child, DesignPart parent)
        {
            PartDefinition childDefinition = _parts.Get(child.PartId), parentDefinition = _parts.Get(parent.PartId);
            AttachmentGeometry.Place(Vector3d.Zero, QuaternionD.Identity, parentDefinition, childDefinition, child.Attachment, _kinds, _settings.RollStep,
                out Vector3d childPosition, out QuaternionD childRotation);
            QuaternionD wanted = childRotation.Inverse.Normalized;
            int best = 0;
            double bestError = double.MaxValue;
            for (int k = 0; k < StepsPerTurn(); k++)
            {
                var candidate = new DesignAttachment(child.InstanceId, child.Attachment.OwnNodeId, child.Attachment.ParentNodeId, k, 0, 0);
                AttachmentGeometry.Place(Vector3d.Zero, QuaternionD.Identity, childDefinition, parentDefinition, candidate, _kinds, _settings.RollStep,
                    out _, out QuaternionD rotation);
                double error = 1 - System.Math.Abs(rotation.X * wanted.X + rotation.Y * wanted.Y + rotation.Z * wanted.Z + rotation.W * wanted.W);
                if (error < bestError - 1e-12)
                {
                    bestError = error;
                    best = k;
                }
            }

            return new DesignAttachment(child.InstanceId, child.Attachment.OwnNodeId, child.Attachment.ParentNodeId, best, 0, 0);
        }

        /// <summary>Copies the parts <paramref name="sub"/> (parents first) under new ids; the copy's top gets <paramref name="topAttachment"/>.</summary>
        static int Copy(Dictionary<int, DesignPart> map, IReadOnlyList<int> sub, int next, DesignAttachment topAttachment, int groupBase, List<int> created)
        {
            var ids = new Dictionary<int, int>(sub.Count);
            for (int i = 0; i < sub.Count; i++)
            {
                ids[sub[i]] = next++;
            }

            for (int i = 0; i < sub.Count; i++)
            {
                DesignPart original = map[sub[i]];
                DesignAttachment attachment = i == 0 ? topAttachment : original.Attachment.WithParent(ids[original.Attachment.ParentInstanceId]);
                int id = ids[sub[i]];
                map[id] = new DesignPart(id, original.PartId, attachment, original.Tweaks, groupBase != 0 ? groupBase + i : 0);
                created.Add(id);
            }

            return next;
        }

        DesignEdit Tweak(VehicleDesign design, int instanceId, EditScope scope, System.Func<DesignPart, PartTweaks> change)
        {
            Dictionary<int, DesignPart> map = ById(design);
            List<int> set = Scope(design, instanceId, scope);
            bool changed = false;
            for (int i = 0; i < set.Count; i++)
            {
                DesignPart member = map[set[i]];
                PartTweaks tweaks = change(member);
                if (!tweaks.Equals(member.Tweaks))
                {
                    map[set[i]] = member.WithTweaks(tweaks);
                    changed = true;
                }
            }

            return changed ? Commit(design, new List<DesignPart>(map.Values), design.RootInstanceId, 0, 0, set) : Refused(design, EditRefusal.NoChange);
        }

        DesignEdit Remove(VehicleDesign design, HashSet<int> removed)
        {
            var parts = new List<DesignPart>(design.Parts.Count);
            for (int i = 0; i < design.Parts.Count; i++)
            {
                if (!removed.Contains(design.Parts[i].InstanceId))
                {
                    parts.Add(design.Parts[i]);
                }
            }

            int root = removed.Contains(design.RootInstanceId) ? -1 : design.RootInstanceId;
            return Commit(design, parts, root, 0, 0, Sorted(removed));
        }

        DesignEdit Commit(VehicleDesign design, List<DesignPart> parts, int root, int nextInstanceId, int nextSymmetryGroup, IReadOnlyList<int> affected) =>
            new DesignEdit(_staging.Normalise(design.WithParts(parts, root, nextInstanceId, nextSymmetryGroup)), EditResult.Applied(affected));

        static List<int> Scope(VehicleDesign design, int instanceId, EditScope scope) =>
            scope == EditScope.SymmetrySet ? new List<int>(design.SymmetrySet(instanceId)) : new List<int> { instanceId };

        static Dictionary<int, DesignPart> ById(VehicleDesign design)
        {
            var map = new Dictionary<int, DesignPart>(design.Parts.Count);
            for (int i = 0; i < design.Parts.Count; i++)
            {
                map[design.Parts[i].InstanceId] = design.Parts[i];
            }

            return map;
        }

        static List<int> Sorted(HashSet<int> ids)
        {
            var list = new List<int>(ids);
            list.Sort();
            return list;
        }

        bool HasTank(DesignPart part, ResourceId resource)
        {
            if (!_parts.TryGet(part.PartId, out PartDefinition definition))
            {
                return false;
            }

            for (int m = 0; m < definition.Modules.Count; m++)
            {
                if (definition.Modules[m] is TankModuleDefinition tank && tank.Resource == resource)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>The highest minimum throttle of the part's engines; null without an engine.</summary>
        double? MinThrottle(DesignPart part)
        {
            if (!_parts.TryGet(part.PartId, out PartDefinition definition))
            {
                return null;
            }

            double? minimum = null;
            for (int m = 0; m < definition.Modules.Count; m++)
            {
                if (definition.Modules[m] is EngineModuleDefinition engine)
                {
                    minimum = System.Math.Max(minimum ?? 0, engine.MinThrottle);
                }
            }

            return minimum;
        }

        int StepsPerTurn() => (int)System.Math.Round(MathD.TwoPi / _settings.RollStep);

        static double AxisDistance(Vector3d p) => System.Math.Sqrt(p.X * p.X + p.Y * p.Y);

        static EditRefusal Map(AttachCompatibility compatibility)
        {
            switch (compatibility)
            {
                case AttachCompatibility.WrongKind: return EditRefusal.WrongNodeKind;
                case AttachCompatibility.WrongDiameter: return EditRefusal.DiameterMismatch;
                case AttachCompatibility.Occupied: return EditRefusal.NodeOccupied;
                case AttachCompatibility.Cycle: return EditRefusal.WouldCreateCycle;
                case AttachCompatibility.UnknownNode: return EditRefusal.UnknownNode;
                default: return EditRefusal.UnknownInstance;
            }
        }

        static DesignEdit Refused(VehicleDesign design, EditRefusal reason) => new DesignEdit(design, EditResult.Refused(reason));

        static DesignEdit Refused(VehicleDesign design, EditRefusal reason, AttachCheck check) => new DesignEdit(design, EditResult.Refused(reason, check));
    }
}
