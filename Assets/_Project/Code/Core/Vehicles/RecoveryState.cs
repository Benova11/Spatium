namespace Spatium.Core.Vehicles
{
    /// <summary>
    /// A vehicle's parachute sequencing (saved; M5 brief §F, UX §10.1): the barometric arm switch, whether the automatic arming
    /// (the heat shield uncovered: the return stage is gone) has happened, the deploy requests consumed and those still to act.
    /// Written by the Control phase (switch, requests) and <c>Recovery.ParachutePhase</c>. A split-off piece starts safe.
    /// </summary>
    public sealed class RecoveryState
    {
        /// <summary>True when the barometric rule may deploy the sets.</summary>
        public bool Armed { get; set; }

        /// <summary>True once the automatic arming has happened (so a pilot's disarm is not undone).</summary>
        public bool AutoArmed { get; set; }

        /// <summary>How many of the pilot's deploy requests (<c>ControlInput.ParachuteDeployRequestCount</c>) have been taken.</summary>
        public int DeployRequestsConsumed { get; set; }

        /// <summary>Deploy requests (the pilot's, a stage activation's) not yet acted on: each deploys the next packed set.</summary>
        public int PendingDeploys { get; set; }
    }
}
