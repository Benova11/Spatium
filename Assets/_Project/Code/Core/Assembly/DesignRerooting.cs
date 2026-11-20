using System.Collections.Generic;
using Spatium.Core.Math;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Assembly
{
    /// <summary>The reference <see cref="IDesignRerooting"/>: each reversed link tries every roll step and keeps the closest attitude.</summary>
    public sealed class DesignRerooting : IDesignRerooting
    {
        readonly IPartCatalog _parts;
        readonly NodeKindTable _kinds;
        readonly AssemblySettings _settings;

        public DesignRerooting(IPartCatalog parts, NodeKindTable kinds, AssemblySettings settings)
        {
            _parts = parts;
            _kinds = kinds;
            _settings = settings;
        }

        public EditRefusal Reroot(VehicleDesign design, int newRoot, IDictionary<int, DesignPart> parts, List<int> path)
        {
            path.Clear();
            path.Add(newRoot);
            while (path[path.Count - 1] != design.RootInstanceId)
            {
                design.TryGetPart(path[path.Count - 1], out DesignPart at);
                if (at.Attachment.RadialAngle != 0 || at.Attachment.RadialHeight != 0)
                {
                    return EditRefusal.InvalidValue;
                }

                path.Add(at.Attachment.ParentInstanceId);
            }

            for (int i = 0; i < path.Count - 1; i++)
            {
                // The original links: the map already holds reversed ones for the parts below.
                design.TryGetPart(path[i], out DesignPart child);
                design.TryGetPart(path[i + 1], out DesignPart parent);
                parts[parent.InstanceId] = parts[parent.InstanceId].WithAttachment(Reverse(child, parent));
            }

            parts[newRoot] = parts[newRoot].WithAttachment(DesignAttachment.None);
            return EditRefusal.None;
        }

        /// <summary>The link of <paramref name="parent"/> hanging from <paramref name="child"/> that keeps both where they are.</summary>
        DesignAttachment Reverse(DesignPart child, DesignPart parent)
        {
            PartDefinition childDefinition = _parts.Get(child.PartId), parentDefinition = _parts.Get(parent.PartId);
            AttachmentGeometry.Place(Vector3d.Zero, QuaternionD.Identity, parentDefinition, childDefinition, child.Attachment, _kinds, _settings.RollStep,
                out _, out QuaternionD childRotation);
            QuaternionD wanted = childRotation.Inverse.Normalized;
            int best = 0;
            double bestError = double.MaxValue;
            int steps = RollSteps.PerTurn(_settings);
            for (int k = 0; k < steps; k++)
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
    }
}
