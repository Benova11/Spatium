namespace Spatium.Services.Input
{
    /// <summary>
    /// The six node-nudge keys (planning UX §3.2): ↑/↓ prograde/retrograde, →/← radial out/in, PgUp/PgDn normal/anti-normal.
    /// Values are bit positions in <see cref="PlanningInputFrame.NudgePressed"/> and <see cref="PlanningInputFrame.NudgeHeld"/>.
    /// </summary>
    public enum PlanningNudge
    {
        Prograde = 0,
        Retrograde = 1,
        RadialOut = 2,
        RadialIn = 3,
        Normal = 4,
        AntiNormal = 5,
    }
}
