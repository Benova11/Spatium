using System.Collections.Generic;
using Spatium.Core.Math;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Assembly
{
    /// <summary>
    /// The reference <see cref="IDesignBlueprintConverter"/>. To a blueprint: the root's tree breadth first (parents before
    /// children, instance-id order among siblings), placements from <see cref="IDesignGeometry"/>, the stage list with loose
    /// ids removed (stages left empty are kept so activation indices match the design's). From a blueprint: each part's
    /// node ids; the radial offset where the part's node does not sit on the parent's declared node (turn about and shift
    /// along the parent's +Z); the roll as the step whose placement matches the blueprint rotation best; the symmetry groups
    /// the editor would have made (<see cref="BlueprintSymmetry"/>: engine rings, evenly spaced radial sets). A blueprint
    /// stores no groups, so the round trip back is unchanged. The payload marker crosses both ways.
    /// </summary>
    public sealed class DesignBlueprintConverter : IDesignBlueprintConverter
    {
        readonly IPartCatalog _parts;
        readonly IDesignGeometry _geometry;
        readonly IAutoStaging _autoStaging;
        readonly NodeKindTable _kinds;
        readonly AssemblySettings _settings;
        readonly ISymmetryPlanner _symmetry;

        public DesignBlueprintConverter(IPartCatalog parts, IDesignGeometry geometry, IAutoStaging autoStaging, NodeKindTable kinds, AssemblySettings settings,
            ISymmetryPlanner symmetry)
        {
            _symmetry = symmetry;
            _parts = parts;
            _geometry = geometry;
            _autoStaging = autoStaging;
            _kinds = kinds;
            _settings = settings;
        }

        public VehicleBlueprint ToBlueprint(VehicleDesign design)
        {
            DesignGeometry geometry = _geometry.Derive(design);
            var placements = new List<PartPlacement>(design.Parts.Count);
            if (design.RootInstanceId >= 0)
            {
                var order = new List<int> { design.RootInstanceId };
                for (int head = 0; head < order.Count; head++)
                {
                    int id = order[head];
                    design.TryGetPart(id, out DesignPart part);
                    geometry.TryGetPlacement(id, out DerivedPlacement placement);
                    DesignAttachment a = part.Attachment;
                    bool isRoot = id == design.RootInstanceId;
                    placements.Add(new PartPlacement(id, part.PartId, isRoot ? -1 : a.ParentInstanceId, isRoot ? null : a.OwnNodeId,
                        isRoot ? null : a.ParentNodeId, placement.Position, placement.Rotation, Settings(part.Tweaks)));
                    IReadOnlyList<DesignPart> children = design.ChildrenOf(id);
                    for (int c = 0; c < children.Count; c++)
                    {
                        order.Add(children[c].InstanceId);
                    }
                }
            }

            var stages = new List<BlueprintStage>(design.Stages.Count);
            for (int s = 0; s < design.Stages.Count; s++)
            {
                var ids = new List<int>();
                IReadOnlyList<int> stage = design.Stages[s].PartInstanceIds;
                for (int k = 0; k < stage.Count; k++)
                {
                    if (design.IsConnected(stage[k]))
                    {
                        ids.Add(stage[k]);
                    }
                }

                stages.Add(new BlueprintStage(ids, design.Stages[s].Role));
            }

            return new VehicleBlueprint(design.Name, placements, stages, design.AscentStageLimit);
        }

        public VehicleDesign FromBlueprint(VehicleBlueprint blueprint)
        {
            var byId = new Dictionary<int, PartPlacement>(blueprint.Parts.Count);
            int root = -1;
            for (int i = 0; i < blueprint.Parts.Count; i++)
            {
                byId[blueprint.Parts[i].InstanceId] = blueprint.Parts[i];
                if (blueprint.Parts[i].ParentInstanceId < 0)
                {
                    root = blueprint.Parts[i].InstanceId;
                }
            }

            var parts = new List<DesignPart>(blueprint.Parts.Count);
            for (int i = 0; i < blueprint.Parts.Count; i++)
            {
                PartPlacement p = blueprint.Parts[i];
                DesignAttachment attachment = DesignAttachment.None;
                if (p.ParentInstanceId >= 0 && byId.TryGetValue(p.ParentInstanceId, out PartPlacement parent))
                {
                    attachment = Recover(p, parent);
                }

                parts.Add(new DesignPart(p.InstanceId, p.PartId, attachment, Tweaks(p.Settings), 0));
            }

            var stages = new List<DesignStage>(blueprint.Stages?.Count ?? 0);
            for (int s = 0; s < (blueprint.Stages?.Count ?? 0); s++)
            {
                stages.Add(new DesignStage(new List<int>(blueprint.Stages[s].PartInstanceIds), StageCondition.Auto, blueprint.Stages[s].Role));
            }

            var manual = new VehicleDesign(blueprint.Name, parts, root, stages, false, 0, 1);
            List<DesignPart> grouped = BlueprintSymmetry.Recognise(manual, _parts, _kinds, _symmetry);
            manual = new VehicleDesign(blueprint.Name, grouped, root, stages, false, 0, 1);
            bool auto = SameStages(_autoStaging.Build(manual), stages);
            return new VehicleDesign(blueprint.Name, grouped, root, stages, auto, 0, 1, blueprint.AscentStageLimit);
        }

        /// <summary>The attachment that reproduces <paramref name="child"/>'s placement under <paramref name="parent"/>.</summary>
        DesignAttachment Recover(PartPlacement child, PartPlacement parent)
        {
            PartDefinition childDefinition = _parts.Get(child.PartId), parentDefinition = _parts.Get(parent.PartId);
            double angle = 0, height = 0;
            if (childDefinition.TryGetAttachNode(child.AttachNodeId, out AttachNodeDefinition own)
                && parentDefinition.TryGetAttachNode(child.ParentAttachNodeId, out AttachNodeDefinition node))
            {
                Vector3d meet = parent.Rotation.Inverse.Rotate(child.Position + child.Rotation.Rotate(own.Position) - parent.Position);
                if (Vector3d.Distance(meet, node.Position) > _settings.NodeMatchTolerance)
                {
                    double declared = System.Math.Sqrt(node.Position.X * node.Position.X + node.Position.Y * node.Position.Y);
                    double actual = System.Math.Sqrt(meet.X * meet.X + meet.Y * meet.Y);
                    if (declared > _settings.NodeMatchTolerance && actual > _settings.NodeMatchTolerance)
                    {
                        angle = MathD.WrapPi(System.Math.Atan2(meet.Y, meet.X) - System.Math.Atan2(node.Position.Y, node.Position.X));
                    }

                    height = meet.Z - node.Position.Z;
                }
            }

            int steps = (int)System.Math.Round(MathD.TwoPi / _settings.RollStep);
            int best = 0;
            double bestError = double.MaxValue;
            for (int k = 0; k < steps; k++)
            {
                var candidate = new DesignAttachment(parent.InstanceId, child.ParentAttachNodeId, child.AttachNodeId, k, angle, height);
                AttachmentGeometry.Place(parent.Position, parent.Rotation, parentDefinition, childDefinition, candidate, _kinds, _settings.RollStep,
                    out _, out QuaternionD rotation);
                QuaternionD q = rotation.Normalized, r = child.Rotation.Normalized;
                double error = 1 - System.Math.Abs(q.X * r.X + q.Y * r.Y + q.Z * r.Z + q.W * r.W);
                if (error < bestError - 1e-12)
                {
                    bestError = error;
                    best = k;
                }
            }

            return new DesignAttachment(parent.InstanceId, child.ParentAttachNodeId, child.AttachNodeId, best, angle, height);
        }

        static PartSettings Settings(PartTweaks tweaks) =>
            tweaks.Fills.Count == 0 && tweaks.ThrustLimit == 1.0 ? PartSettings.Default : new PartSettings(tweaks.Fills, tweaks.ThrustLimit);

        static PartTweaks Tweaks(PartSettings settings) =>
            settings.Fills.Count == 0 && settings.ThrustLimit == 1.0 ? PartTweaks.Default : new PartTweaks(settings.Fills, settings.ThrustLimit, false);

        static bool SameStages(IReadOnlyList<DesignStage> a, IReadOnlyList<DesignStage> b)
        {
            if (a.Count != b.Count)
            {
                return false;
            }

            for (int s = 0; s < a.Count; s++)
            {
                if (a[s].PartInstanceIds.Count != b[s].PartInstanceIds.Count)
                {
                    return false;
                }

                for (int k = 0; k < a[s].PartInstanceIds.Count; k++)
                {
                    if (a[s].PartInstanceIds[k] != b[s].PartInstanceIds[k])
                    {
                        return false;
                    }
                }
            }

            return true;
        }
    }
}
