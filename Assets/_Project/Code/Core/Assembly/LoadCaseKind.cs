namespace Spatium.Core.Assembly
{
    /// <summary>The reference load cases (UX §7/§9 <c>[Pad][Lift-off][Max-Q][Peak accel]</c>; stable values).</summary>
    public enum LoadCaseKind
    {
        /// <summary>On the pad, held by the clamps (or standing on its lowest parts), 1 g, engines off, tanks as loaded.</summary>
        Pad = 0,
        /// <summary>Just released: the first stage's engines at full (limited) thrust at surface pressure, 1 g, tanks as loaded.</summary>
        LiftOff = 1,
        /// <summary>Max-Q: q, Mach and α of <see cref="ReferenceLoadCases.MaxQ"/>, first stage at full thrust, gimbals trimming the aerodynamic moment as far as they can, lift-off mass state.</summary>
        MaxQ = 2,
        /// <summary>
        /// A propulsive stage at burnout, its propellant spent: its engines at the pressure at burnout, at full thrust or — when
        /// that would exceed it — throttled to the ascent program's acceleration limit (the greatest acceleration it flies).
        /// </summary>
        StageBurnout = 3,
    }
}
