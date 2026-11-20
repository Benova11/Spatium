namespace Spatium.Services.Input
{
    /// <summary>The map's planning keys (planning UX §9), wrapped (rules §10).</summary>
    public interface IPlanningInput
    {
        /// <summary>The planning keys for this frame.</summary>
        PlanningInputFrame Read();
    }
}
