using System;
using Spatium.Core.Vehicles;

namespace Spatium.Gameplay.Vehicles.Data
{
    /// <summary>A launch clamp module (authoring form): holds the vehicle on the pad until its stage releases it.</summary>
    [Serializable]
    public sealed class LaunchClampModuleData : PartModuleData
    {
        public override IPartModuleDefinition ToDefinition() => new LaunchClampModuleDefinition();
    }
}
