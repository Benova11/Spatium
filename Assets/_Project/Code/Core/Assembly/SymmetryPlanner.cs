using System.Collections.Generic;
using Spatium.Core.Math;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Assembly
{
    /// <summary>The reference <see cref="ISymmetryPlanner"/>. Symmetry counts are 1, 2, 3, 4, 6 and 8; engine rings match within 1 cm.</summary>
    public sealed class SymmetryPlanner : ISymmetryPlanner
    {
        static readonly int[] SymmetryCounts = { 1, 2, 3, 4, 6, 8 };
        const double RingTolerance = 0.01;

        readonly IPartCatalog _parts;
        readonly NodeKindTable _kinds;
        readonly AssemblySettings _settings;

        public SymmetryPlanner(IPartCatalog parts, NodeKindTable kinds, AssemblySettings settings)
        {
            _parts = parts;
            _kinds = kinds;
            _settings = settings;
        }

        public EditRefusal Plan(VehicleDesign design, AttachTarget target, int symmetry, List<AttachTarget> targets)
        {
            targets.Clear();
            targets.Add(target);
            if (System.Array.IndexOf(SymmetryCounts, symmetry) < 0)
            {
                return EditRefusal.InvalidSymmetry;
            }

            if (symmetry == 1)
            {
                return EditRefusal.None;
            }

            if (!design.TryGetPart(target.ParentInstanceId, out DesignPart parent) || !_parts.TryGet(parent.PartId, out PartDefinition definition))
            {
                return EditRefusal.UnknownInstance;
            }

            if (!definition.TryGetAttachNode(target.ParentNodeId, out AttachNodeDefinition node) || _kinds.KindOf(node) != NodeKind.Radial)
            {
                return EditRefusal.InvalidSymmetry;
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

            return EditRefusal.None;
        }

        public bool EngineRing(string mountPartId, string engineNodeId, List<string> nodeIds)
        {
            nodeIds.Clear();
            if (!_parts.TryGet(mountPartId, out PartDefinition mount) || !mount.TryGetAttachNode(engineNodeId, out AttachNodeDefinition picked)
                || _kinds.KindOf(picked) != NodeKind.Engine)
            {
                return false;
            }

            double ring = AxisDistance(picked.Position);
            for (int k = 0; k < mount.AttachNodes.Count; k++)
            {
                AttachNodeDefinition node = mount.AttachNodes[k];
                if (_kinds.KindOf(node) == NodeKind.Engine && System.Math.Abs(AxisDistance(node.Position) - ring) <= RingTolerance)
                {
                    nodeIds.Add(node.Id);
                }
            }

            return true;
        }

        static double AxisDistance(Vector3d p) => System.Math.Sqrt(p.X * p.X + p.Y * p.Y);
    }
}
