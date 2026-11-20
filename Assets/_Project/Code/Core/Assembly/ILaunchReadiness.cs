namespace Spatium.Core.Assembly
{
    /// <summary>
    /// The one home of launch readiness (UX §9, §12): a design may launch when the hall has a vehicle and the checklist
    /// (<see cref="IDesignChecklist"/> on the design's full read-out) has no blocker. The UI's Launch button and the
    /// <c>Ctrl+Enter</c> key both ask it.
    /// </summary>
    public interface ILaunchReadiness
    {
        /// <summary>
        /// The verdict on <paramref name="design"/>: <see cref="LaunchRefusal.EmptyHall"/>, <see cref="LaunchRefusal.Blockers"/> or
        /// allowed. Analyses the design unless it is the design last judged (designs are immutable values).
        /// </summary>
        LaunchVerdict Check(VehicleDesign design);

        /// <summary>
        /// The verdict on <paramref name="design"/> from <paramref name="checklist"/>, already evaluated on its read-out (the
        /// screen's, for any target: no blocker depends on one) — no second analysis. Remembered for <see cref="Check(VehicleDesign)"/>.
        /// </summary>
        LaunchVerdict Check(VehicleDesign design, DesignChecklist checklist);
    }
}
