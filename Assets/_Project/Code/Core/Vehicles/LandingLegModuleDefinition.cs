using System;
using Spatium.Core.Math;

namespace Spatium.Core.Vehicles
{
    /// <summary>
    /// A landing leg (M4 brief §D, contact v1): a shock strut ending in a footpad. Data for the Contact phase; numbers come from
    /// the part's art sidecar (<c>mechanism.shock_absorber</c>), authored once by the catalogue builder.
    /// <para>The suspension is a spring-damper of <see cref="SpringStiffness"/> k and <see cref="Damping"/> c over
    /// <see cref="Stroke"/>, acting on the pad's penetration along the ground normal: F = max(0, k·s + c·ṡ), s ∈ [0, stroke]
    /// (brief §D). k and c are the strut's rates referred to the pad's normal travel, the convention of the reference
    /// mission's leg numbers (static stroke mg/(4k), ζ = 4c/(2√(4km))); <see cref="StrutAxis"/> records the piston's direction
    /// for presentation. Past the stroke the bump stop of <c>ContactSettings</c> engages.</para>
    /// </summary>
    public sealed class LandingLegModuleDefinition : IPartModuleDefinition
    {
        public LandingLegModuleDefinition(
            double springStiffness,
            double damping,
            double stroke,
            Vector3d footPosition,
            Vector3d strutAxis,
            double deployTime,
            double maxLoad)
        {
            if (!(springStiffness > 0) || !(damping >= 0) || !(stroke > 0)) throw new ArgumentOutOfRangeException(nameof(springStiffness));
            if (!(deployTime > 0) || !(maxLoad > 0)) throw new ArgumentOutOfRangeException(nameof(deployTime));
            if (!(strutAxis.SqrMagnitude > 0)) throw new ArgumentOutOfRangeException(nameof(strutAxis));
            SpringStiffness = springStiffness;
            Damping = damping;
            Stroke = stroke;
            FootPosition = footPosition;
            StrutAxis = strutAxis.Normalized;
            DeployTime = deployTime;
            MaxLoad = maxLoad;
        }

        /// <summary>Suspension stiffness k, N/m (at the pad, along the ground normal).</summary>
        public double SpringStiffness { get; }

        /// <summary>Suspension damping c, N·s/m.</summary>
        public double Damping { get; }

        /// <summary>Suspension travel, m.</summary>
        public double Stroke { get; }

        /// <summary>The footpad's contact point (pad bottom, strut fully extended and the leg deployed), m, part frame.</summary>
        public Vector3d FootPosition { get; }

        /// <summary>The strut's direction from its hinge toward the pad (unit, part frame): the piston compresses along −axis.</summary>
        public Vector3d StrutAxis { get; }

        /// <summary>Stowed → deployed (or back) at full travel, s.</summary>
        public double DeployTime { get; }

        /// <summary>The pad load the leg is rated for, N (brief §D: 150 kN); above it the touchdown report flags the leg overloaded.</summary>
        public double MaxLoad { get; }

        public IPartModuleState CreateState() => new LandingLegModuleState();
    }
}
