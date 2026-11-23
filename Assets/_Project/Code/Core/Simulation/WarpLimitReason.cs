namespace Spatium.Core.Simulation
{
    /// <summary>Why a vehicle keeps the simulation off rails (and so caps warp at physics warp). The HUD prints it.</summary>
    public enum WarpLimitReason
    {
        /// <summary>Nothing limits: the vehicle may be advanced analytically.</summary>
        None,

        /// <summary>An engine is producing (or about to produce) thrust.</summary>
        EngineFiring,

        /// <summary>Inside the reference body's atmosphere.</summary>
        InAtmosphere,

        /// <summary>Below the analytic-coasting floor above an airless body's terrain.</summary>
        NearSurface,

        /// <summary>The attitude hold is still slewing toward its target.</summary>
        Turning,

        /// <summary>The pilot is commanding rotation or a stage.</summary>
        PilotInput,

        /// <summary>DESCENT near the ground: real time only (an <see cref="IWarpCeiling"/>, not the rails rule).</summary>
        Landing,

        /// <summary>Solar wings deploying: physics warp at most (UX living-vehicle §7, an <see cref="IWarpCeiling"/>).</summary>
        WingsDeploying,

        /// <summary>Solar wings stowing: physics warp at most.</summary>
        WingsStowing,

        /// <summary>The high-gain antenna deploying: physics warp at most.</summary>
        AntennaDeploying,

        /// <summary>The high-gain antenna stowing: physics warp at most.</summary>
        AntennaStowing,
    }
}
