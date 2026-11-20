using System.Collections.Generic;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Assembly
{
    /// <summary>
    /// The reference <see cref="IDesignOperations"/>. Symmetry and engine-ring positions come from
    /// <see cref="ISymmetryPlanner"/>, re-rooting from <see cref="IDesignRerooting"/>, tweakable ranges from
    /// <see cref="ITweakableRules"/>, copies from <see cref="SubAssemblyCopy"/>; this class applies them and keeps staging up to
    /// date. A placement's roll is part of the placement (one edit, one undo step).
    /// </summary>
    public sealed class DesignOperations : IDesignOperations
    {
        readonly IPartCatalog _parts;
        readonly IAttachmentRules _rules;
        readonly IStagingOperations _staging;
        readonly ISymmetryPlanner _symmetry;
        readonly IDesignRerooting _rerooting;
        readonly ITweakableRules _tweakables;
        readonly AssemblySettings _settings;

        public DesignOperations(IPartCatalog parts, IAttachmentRules rules, IStagingOperations staging, ISymmetryPlanner symmetry,
            IDesignRerooting rerooting, ITweakableRules tweakables, AssemblySettings settings)
        {
            _parts = parts;
            _rules = rules;
            _staging = staging;
            _symmetry = symmetry;
            _rerooting = rerooting;
            _tweakables = tweakables;
            _settings = settings;
        }

        public DesignEdit Place(VehicleDesign design, DesignPlacement placement)
        {
            switch (placement.Kind)
            {
                case PlacementKind.Root: return AddRoot(design, placement.PartId);
                case PlacementKind.Loose: return AddLoose(design, placement.PartId);
                case PlacementKind.Part:
                    return AddPart(design, placement.PartId, placement.OwnNodeId, placement.Target, placement.Symmetry, placement.RollSteps);
                case PlacementKind.EngineCluster:
                    return FillEngineCluster(design, placement.PartId, placement.Target.ParentInstanceId, placement.Target.ParentNodeId, placement.RollSteps);
                case PlacementKind.SubAssembly:
                    return Attach(design, placement.SubAssemblyRoot, placement.OwnNodeId, placement.Target, placement.Symmetry, placement.RollSteps);
                default: return Refused(design, EditRefusal.InvalidValue);
            }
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

        public DesignEdit AddPart(VehicleDesign design, string partId, string ownNodeId, AttachTarget target, int symmetry, int rollSteps = 0)
        {
            if (!_parts.TryGet(partId, out _))
            {
                return Refused(design, EditRefusal.UnknownPart);
            }

            var targets = new List<AttachTarget>();
            EditRefusal planned = _symmetry.Plan(design, target, symmetry, targets);
            if (planned != EditRefusal.None)
            {
                return Refused(design, planned);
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

            int roll = RollSteps.Wrap(rollSteps, _settings);
            var parts = new List<DesignPart>(design.Parts);
            var created = new List<int>(targets.Count);
            int group = targets.Count > 1 ? design.NextSymmetryGroup : 0;
            int next = design.NextInstanceId;
            for (int j = 0; j < targets.Count; j++)
            {
                AttachTarget t = targets[j];
                parts.Add(new DesignPart(next, partId, new DesignAttachment(t.ParentInstanceId, t.ParentNodeId, ownNodeId, roll, t.RadialAngle, t.RadialHeight),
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

        public DesignEdit FillEngineCluster(VehicleDesign design, string enginePartId, int mountInstanceId, string engineNodeId, int rollSteps = 0)
        {
            if (!_parts.TryGet(enginePartId, out _))
            {
                return Refused(design, EditRefusal.UnknownPart);
            }

            if (!design.TryGetPart(mountInstanceId, out DesignPart mount))
            {
                return Refused(design, EditRefusal.UnknownInstance);
            }

            var ring = new List<string>();
            if (!_symmetry.EngineRing(mount.PartId, engineNodeId, ring))
            {
                return Refused(design, EditRefusal.NoFreeEnginePosition);
            }

            int roll = RollSteps.Wrap(rollSteps, _settings);
            var added = new List<DesignPart>();
            var created = new List<int>();
            int next = design.NextInstanceId;
            AttachCheck pickedCheck = default;
            for (int k = 0; k < ring.Count; k++)
            {
                var target = new AttachTarget(mountInstanceId, ring[k]);
                bool fits = _rules.TryFindOwnNode(design, enginePartId, target, out string ownNodeId, out AttachCheck check);
                if (ring[k] == engineNodeId)
                {
                    pickedCheck = check;
                }

                if (fits)
                {
                    added.Add(new DesignPart(next, enginePartId, new DesignAttachment(mountInstanceId, ring[k], ownNodeId, roll, 0, 0), PartTweaks.Default, 0));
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

            int group = created.Count > 1 ? design.NextSymmetryGroup : 0;
            var parts = new List<DesignPart>(design.Parts.Count + added.Count);
            parts.AddRange(design.Parts);
            for (int i = 0; i < added.Count; i++)
            {
                parts.Add(group != 0 ? added[i].WithSymmetryGroup(group) : added[i]);
            }

            return Commit(design, parts, design.RootInstanceId, next, design.NextSymmetryGroup + (group != 0 ? 1 : 0), created);
        }

        public DesignEdit Attach(VehicleDesign design, int subAssemblyRoot, string ownNodeId, AttachTarget target, int symmetry, int rollSteps = 0)
        {
            if (!design.TryGetPart(subAssemblyRoot, out DesignPart top))
            {
                return Refused(design, EditRefusal.UnknownInstance);
            }

            if (subAssemblyRoot == design.RootInstanceId)
            {
                return Refused(design, EditRefusal.WouldCreateCycle);
            }

            var targets = new List<AttachTarget>();
            EditRefusal planned = _symmetry.Plan(design, target, symmetry, targets);
            if (planned != EditRefusal.None)
            {
                return Refused(design, planned);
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

            int roll = RollSteps.Wrap(rollSteps, _settings);
            Dictionary<int, DesignPart> map = ById(design);
            int groupBase = targets.Count > 1 ? design.NextSymmetryGroup : 0;
            map[subAssemblyRoot] = top.WithAttachment(new DesignAttachment(target.ParentInstanceId, target.ParentNodeId, ownNodeId, roll, target.RadialAngle,
                target.RadialHeight));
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
                var copyTop = new DesignAttachment(t.ParentInstanceId, t.ParentNodeId, ownNodeId, roll, t.RadialAngle, t.RadialHeight);
                next = SubAssemblyCopy.Copy(map, sub, next, copyTop, groupBase, created);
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
            int next = SubAssemblyCopy.Copy(map, sub, design.NextInstanceId, DesignAttachment.None, 0, created);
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

            if (RollSteps.Wrap(steps, _settings) == 0)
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
                    map[set[i]] = member.WithAttachment(member.Attachment.WithRoll(RollSteps.Wrap(member.Attachment.RollSteps + steps, _settings)));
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
                return Refused(design, EditRefusal.NotConnected);
            }

            var path = new List<int>();
            EditRefusal rerooted = _rerooting.Reroot(design, instanceId, map, path);
            return rerooted != EditRefusal.None ? Refused(design, rerooted) : Commit(design, new List<DesignPart>(map.Values), instanceId, 0, 0, path);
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

            if (!(fraction >= 0 && fraction <= 1) || !_tweakables.HasTank(part.PartId, resource))
            {
                return Refused(design, EditRefusal.InvalidValue);
            }

            return Tweak(design, instanceId, scope, p => _tweakables.HasTank(p.PartId, resource) ? p.Tweaks.WithFill(resource, fraction) : p.Tweaks);
        }

        public DesignEdit SetThrustLimit(VehicleDesign design, int instanceId, double limit, EditScope scope)
        {
            if (!design.TryGetPart(instanceId, out DesignPart part))
            {
                return Refused(design, EditRefusal.UnknownInstance);
            }

            if (!_tweakables.TryGetMinimumThrustLimit(part.PartId, out double minimum) || !(limit >= minimum - 1e-12 && limit <= 1))
            {
                return Refused(design, EditRefusal.InvalidValue);
            }

            return Tweak(design, instanceId, scope,
                p => _tweakables.TryGetMinimumThrustLimit(p.PartId, out double m) && limit >= m - 1e-12 ? p.Tweaks.WithThrustLimit(limit) : p.Tweaks);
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
            if (!DesignNames.IsValid(name))
            {
                return Refused(design, EditRefusal.InvalidValue);
            }

            string trimmed = DesignNames.Normalise(name);
            return trimmed == design.Name ? Refused(design, EditRefusal.NoChange) : new DesignEdit(design.WithName(trimmed), EditResult.Applied(null));
        }

        // ---- helpers ------------------------------------------------------------------------------------------------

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
