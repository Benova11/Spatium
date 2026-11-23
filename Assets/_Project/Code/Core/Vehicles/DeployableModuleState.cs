namespace Spatium.Core.Vehicles
{
    /// <summary>
    /// A deployable appendage's runtime state (saved): the extension <see cref="Extension"/> at <see cref="ChangedAt"/> and the
    /// target it moves toward at 1/<see cref="IDeployableModule.DeployTime"/> per second (<see cref="DeployableRule"/>).
    /// </summary>
    public sealed class DeployableModuleState : IPartModuleState
    {
        /// <summary>For a save's reader (S6 gate-4 S4): a field the file lacks keeps this default.</summary>
        DeployableModuleState()
        {
        }

        public DeployableModuleState(DeployTarget target)
        {
            Target = target;
            Extension = target == DeployTarget.Deployed ? 1 : 0;
        }

        public DeployTarget Target { get; set; }

        /// <summary>Extension at <see cref="ChangedAt"/>, 0 stowed … 1 deployed.</summary>
        public double Extension { get; set; }

        /// <summary>When the last command was given, s.</summary>
        public double ChangedAt { get; set; }
    }
}
