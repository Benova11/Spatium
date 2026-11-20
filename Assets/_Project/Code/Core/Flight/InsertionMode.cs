namespace Spatium.Core.Flight
{
    /// <summary>
    /// How powered explicit guidance inserts into the target orbit (flight-dynamics brief §A). Only <see cref="Direct"/> is
    /// built and verified (it is the shipping setting). The free-radius target of <see cref="ViaApoapsis"/> is in the
    /// corrector but does not yet converge (with r_d free the solution chases its own rising radius) and the coast and
    /// circularisation after its cut-off are not built; <see cref="Auto"/>'s turn trigger (|λ̇|·t_go &gt; 0.5 rad) would also
    /// fire on stock vehicles handed over during the first stage. Both wait for the node-execution task.
    /// </summary>
    /// <remarks><see cref="Direct"/> is 0 (astrodynamics review): a default or missing serialized value selects the built mode.</remarks>
    public enum InsertionMode
    {
        /// <summary>Direct while it works; latches <see cref="ViaApoapsis"/> once the direct solution fails (the brief's triggers).</summary>
        Auto = 1,

        /// <summary>Burn straight into the circular orbit: r = r_t, flight-path angle 0, v = √(μ/r_t) at cut-off.</summary>
        Direct = 0,

        /// <summary>
        /// Free radius: cut off on an orbit whose apoapsis is the target (periapsis at least the safe altitude), coast up,
        /// and circularise there.
        /// </summary>
        ViaApoapsis = 2,
    }
}
