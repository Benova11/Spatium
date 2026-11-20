namespace Spatium.Core.Assembly
{
    /// <summary>
    /// Resolves stage conditions to numbers from the body catalog and the atmosphere model: surface = the body's
    /// atmosphere at altitude 0 (0 Pa on an airless body), vacuum = 0 Pa; gravity = μ/R² of the body. Auto is, for a stage
    /// fired on the pad, the launch body's (<see cref="AssemblySettings.LaunchBody"/>) <see cref="StageConditionKind.Ascent"/>
    /// when it has an atmosphere (its surface otherwise), and its vacuum for a stage fired in flight. It also states what a
    /// resolved condition's air costs a burn (<see cref="BackPressureLoss"/>) and its pressure later in the burn.
    /// </summary>
    public interface IStageConditionResolver
    {
        /// <summary>Resolves <paramref name="condition"/> for a stage that fires on the pad (before lift-off).</summary>
        ResolvedCondition ResolveOnPad(StageCondition condition);

        /// <summary>Resolves <paramref name="condition"/> for a stage that fires in flight.</summary>
        ResolvedCondition ResolveInFlight(StageCondition condition);

        /// <summary>
        /// The ambient pressure <paramref name="time"/> s after the stage under <paramref name="condition"/> lit, Pa: along the
        /// reference ascent for <see cref="StageConditionKind.Ascent"/>, else the condition's constant pressure.
        /// </summary>
        double PressureAfter(in ResolvedCondition condition, double time);

        /// <summary>
        /// The Δv the ambient pressure takes from a burn, m/s: ∫ A·p(t) / m(t) dt over the burn, with A the lit engines' total
        /// effective exit area (<paramref name="exitArea"/>, m²; thrust = vacuum thrust − p·A), m(t) = m₀ − ṁ·t from
        /// <paramref name="massAtIgnition"/> (kg) at <paramref name="massFlow"/> (kg/s) for <paramref name="burnTime"/> s, and p(t)
        /// from <see cref="PressureAfter"/>. For a constant pressure this is p·A/ṁ·ln(m₀/m_f): vacuum Δv less it is the rocket
        /// equation at that pressure.
        /// </summary>
        double BackPressureLoss(in ResolvedCondition condition, double exitArea, double massAtIgnition, double massFlow, double burnTime);
    }
}
