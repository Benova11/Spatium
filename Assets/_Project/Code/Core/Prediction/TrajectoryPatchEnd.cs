namespace Spatium.Core.Prediction
{
    /// <summary>How a <see cref="TrajectoryPatch"/> ends.</summary>
    public enum TrajectoryPatchEnd
    {
        /// <summary>A bound orbit that stays in its body's region for a full period: the patch is one revolution and the prediction stops.</summary>
        ClosedOrbit = 0,

        /// <summary>The trajectory changes reference body; the next patch continues about the new one.</summary>
        ReferenceChange = 1,

        /// <summary>The trajectory reaches the terrain (through <see cref="IImpactSearch"/>, not the bare reference radius); the prediction stops.</summary>
        Impact = 2,

        /// <summary>The prediction horizon (or the patch budget) is reached.</summary>
        Horizon = 3,

        /// <summary>A manoeuvre node; the next patch starts with its delta-v applied.</summary>
        Manoeuvre = 4,
    }
}
