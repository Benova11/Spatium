using System.Collections.Generic;
using Spatium.Core.Math;

namespace Spatium.Core.Vehicles
{
    /// <summary>One part instance in a vehicle (plain data). Placement is in the vehicle frame and never changes.</summary>
    public sealed class PartState : IPartReader
    {
        public int InstanceId { get; set; }
        public string DefinitionId { get; set; }
        public int ParentInstanceId { get; set; } = -1;

        /// <summary>This part's node that attaches to the parent.</summary>
        public string AttachNodeId { get; set; }

        /// <summary>The parent's node this part attaches to.</summary>
        public string ParentAttachNodeId { get; set; }

        public Vector3d Position { get; set; }
        public QuaternionD Rotation { get; set; } = QuaternionD.Identity;

        /// <summary>Module states, parallel to <see cref="PartDefinition.Modules"/>.</summary>
        public List<IPartModuleState> Modules { get; set; } = new List<IPartModuleState>();

        IReadOnlyList<IPartModuleReader> IPartReader.Modules => Modules;
    }
}
