using System;
using Spatium.Core.Math;
using Spatium.Core.Vehicles;

namespace Spatium.Gameplay.Vehicles.Data
{
    /// <summary>
    /// A landing leg (authoring form; maps to <see cref="LandingLegModuleDefinition"/>): the shock strut's spring, damper and
    /// stroke, the pad's contact point and the strut's direction in the part frame (origin at the bounding cylinder's centre),
    /// the deploy time and the pad's rated load. SI units. Authored from the part's art sidecar (<c>mechanism</c>).
    /// </summary>
    [Serializable]
    public sealed class LandingLegModuleData : PartModuleData
    {
        public double springStiffness;
        public double damping;
        public double stroke;
        public double footX, footY, footZ;
        public double strutAxisX, strutAxisY, strutAxisZ;
        public double deployTime;
        public double maxLoad;

        public override IPartModuleDefinition ToDefinition() => new LandingLegModuleDefinition(springStiffness, damping, stroke,
            new Vector3d(footX, footY, footZ), new Vector3d(strutAxisX, strutAxisY, strutAxisZ), deployTime, maxLoad);
    }
}
