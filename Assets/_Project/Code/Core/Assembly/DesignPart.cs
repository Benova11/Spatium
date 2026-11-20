using System;

namespace Spatium.Core.Assembly
{
    /// <summary>
    /// One part instance in a <see cref="VehicleDesign"/> (immutable): its definition, how it attaches, its tweakables and
    /// its symmetry group (parts placed as copies of one another share a group id and are edited as one; 0 = none).
    /// </summary>
    public sealed class DesignPart : IEquatable<DesignPart>
    {
        public DesignPart(int instanceId, string partId, DesignAttachment attachment, PartTweaks tweaks, int symmetryGroup)
        {
            InstanceId = instanceId;
            PartId = partId;
            Attachment = attachment ?? DesignAttachment.None;
            Tweaks = tweaks ?? PartTweaks.Default;
            SymmetryGroup = symmetryGroup;
        }

        /// <summary>Unique within the design, ≥ 0 (it becomes the blueprint's instance id).</summary>
        public int InstanceId { get; }
        /// <summary>The part definition id (may name a part the catalog no longer has: see <see cref="IMissingParts"/>).</summary>
        public string PartId { get; }
        public DesignAttachment Attachment { get; }
        public PartTweaks Tweaks { get; }
        /// <summary>Symmetry group id; 0 when the part is in none.</summary>
        public int SymmetryGroup { get; }

        public DesignPart WithAttachment(DesignAttachment attachment) => new DesignPart(InstanceId, PartId, attachment, Tweaks, SymmetryGroup);

        public DesignPart WithTweaks(PartTweaks tweaks) => new DesignPart(InstanceId, PartId, Attachment, tweaks, SymmetryGroup);

        public DesignPart WithSymmetryGroup(int group) => new DesignPart(InstanceId, PartId, Attachment, Tweaks, group);

        public bool Equals(DesignPart other) =>
            other != null && InstanceId == other.InstanceId && string.Equals(PartId, other.PartId, StringComparison.Ordinal)
            && Attachment.Equals(other.Attachment) && Tweaks.Equals(other.Tweaks) && SymmetryGroup == other.SymmetryGroup;

        public override bool Equals(object obj) => obj is DesignPart other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(InstanceId, PartId, SymmetryGroup);
    }
}
