using Spatium.Core.Bodies;

namespace Spatium.Core.Assembly
{
    /// <summary>A stage condition resolved to numbers (UX <c>stage[i].conditions</c> {body, pressure_pa, g_mps2, is_auto}).</summary>
    public readonly struct ResolvedCondition
    {
        public ResolvedCondition(StageCondition spec, StageConditionKind effectiveKind, BodyId body, double ambientPressure, double surfaceGravity)
        {
            Spec = spec;
            EffectiveKind = effectiveKind;
            Body = body;
            AmbientPressure = ambientPressure;
            SurfaceGravity = surfaceGravity;
        }

        /// <summary>The condition as set on the stage (possibly <see cref="StageConditionKind.Auto"/>).</summary>
        public StageCondition Spec { get; }
        /// <summary>What it resolved to: <see cref="StageConditionKind.Surface"/>, <see cref="StageConditionKind.Vacuum"/> or <see cref="StageConditionKind.Ascent"/>.</summary>
        public StageConditionKind EffectiveKind { get; }
        public BodyId Body { get; }
        /// <summary>Ambient pressure the engines work against at ignition, Pa (0 in vacuum; the surface's for the ascent).</summary>
        public double AmbientPressure { get; }
        /// <summary>The body's surface gravity μ/R², m/s² (the TWR denominator's g).</summary>
        public double SurfaceGravity { get; }
        public bool IsAuto => Spec.Kind == StageConditionKind.Auto;
    }
}
