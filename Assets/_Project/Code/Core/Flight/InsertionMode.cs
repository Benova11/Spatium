namespace Spatium.Core.Flight
{
    /// <summary>How powered explicit guidance inserts into the target orbit (flight-dynamics brief §A).</summary>
    public enum InsertionMode
    {
        /// <summary>Direct while it works; latches <see cref="ViaApoapsis"/> once the direct solution fails (the brief's triggers).</summary>
        Auto = 0,

        /// <summary>Burn straight into the circular orbit: r = r_t, flight-path angle 0, v = √(μ/r_t) at cut-off.</summary>
        Direct = 1,

        /// <summary>
        /// Free radius: cut off on an orbit whose apoapsis is the target (periapsis at least the safe altitude), coast up,
        /// and circularise there.
        /// </summary>
        ViaApoapsis = 2,
    }
}
