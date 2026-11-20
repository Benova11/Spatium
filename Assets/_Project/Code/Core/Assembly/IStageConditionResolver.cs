namespace Spatium.Core.Assembly
{
    /// <summary>
    /// Resolves stage conditions to numbers from the body catalog and the atmosphere model: surface = the body's
    /// atmosphere at altitude 0 (0 Pa on an airless body), vacuum = 0 Pa; gravity = μ/R² of the body. Auto is the
    /// launch body's (<see cref="AssemblySettings.LaunchBody"/>) surface for a stage fired on the pad, its vacuum otherwise.
    /// </summary>
    public interface IStageConditionResolver
    {
        /// <summary>Resolves <paramref name="condition"/> for a stage that fires on the pad (before lift-off).</summary>
        ResolvedCondition ResolveOnPad(StageCondition condition);

        /// <summary>Resolves <paramref name="condition"/> for a stage that fires in flight.</summary>
        ResolvedCondition ResolveInFlight(StageCondition condition);
    }
}
