namespace Spatium.Core.Prediction
{
    /// <summary>
    /// What a <see cref="TrajectoryPatch"/> is, for drawing and read-outs (UX §3.3, §12). Derived in one place by the
    /// predictor: an impact or a reference change decides it; otherwise the conic's shape does.
    /// </summary>
    public enum TrajectoryPatchKind
    {
        /// <summary>A bound conic (e &lt; 1) that does not end in impact or a reference change.</summary>
        Elliptic = 0,

        /// <summary>An open conic (e ≥ 1) that does not end in impact or a reference change.</summary>
        Hyperbolic = 1,

        /// <summary>The patch ends on the terrain (<see cref="TrajectoryPatchEnd.Impact"/>).</summary>
        Impact = 2,

        /// <summary>The patch ends leaving its body's region for the parent's (SOI exit).</summary>
        Escape = 3,

        /// <summary>The patch ends entering a child body's region (SOI entry).</summary>
        Encounter = 4,
    }
}
