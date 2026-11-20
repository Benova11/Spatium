namespace Spatium.Core.Assembly
{
    /// <summary>
    /// Launch readiness (UX §9) from a design and its read-out. Blockers: no command part, no engine lit in S1, lift-off TWR
    /// below 1, loose parts, empty staging, clamps unstaged, part limit exceeded, missing part definitions. Cautions and
    /// advisories: Δv short of the target, CoP ahead of the CoM (judged by gimbal authority at max-Q), connections near or
    /// over their limits at a reference case, engines with no reachable propellant, an unbalanced thrust line, staging
    /// mistakes, taller than the hall.
    /// </summary>
    public interface IDesignChecklist
    {
        /// <summary>The checklist of <paramref name="readout"/>'s design.</summary>
        DesignChecklist Evaluate(DesignReadout readout);
    }
}
