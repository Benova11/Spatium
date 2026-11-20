namespace Spatium.Core.Assembly
{
    /// <summary>The Δv budget strip's rule (stated on <see cref="DeltaVBudget"/>).</summary>
    public interface IDeltaVBudget
    {
        DeltaVBudget Assign(StagePerformance performance, MissionTargetDefinition target);
    }
}
