namespace Spatium.Core.Vehicles
{
    /// <summary>The one home of a deployable's extension in time (pure functions of its definition and state).</summary>
    public static class DeployableRule
    {
        /// <summary>The extension at <paramref name="time"/>, 0 … 1.</summary>
        public static double Extension(IDeployableModule module, DeployableModuleState state, double time)
        {
            if (!(module.DeployTime > 0))
            {
                return state.Target == DeployTarget.Deployed ? 1 : 0;
            }

            double travel = System.Math.Max(0.0, time - state.ChangedAt) / module.DeployTime;
            double e = state.Target == DeployTarget.Deployed ? state.Extension + travel : state.Extension - travel;
            return e < 0 ? 0 : e > 1 ? 1 : e;
        }

        /// <summary>True when fully deployed at <paramref name="time"/> (it works only then).</summary>
        public static bool IsDeployed(IDeployableModule module, DeployableModuleState state, double time) => Extension(module, state, time) >= 1.0;

        /// <summary>True when fully stowed at <paramref name="time"/> (only then is it safe above its load limit).</summary>
        public static bool IsStowed(IDeployableModule module, DeployableModuleState state, double time) => Extension(module, state, time) <= 0.0;

        /// <summary>Seconds until the motion in progress ends (0 when at rest).</summary>
        public static double TimeToRest(IDeployableModule module, DeployableModuleState state, double time)
        {
            double e = Extension(module, state, time);
            double left = state.Target == DeployTarget.Deployed ? 1 - e : e;
            return left > 0 && module.DeployTime > 0 ? left * module.DeployTime : 0;
        }

        /// <summary>Sets the appendage moving toward <paramref name="target"/> from where it is at <paramref name="time"/>.</summary>
        public static void Command(IDeployableModule module, DeployableModuleState state, DeployTarget target, double time)
        {
            state.Extension = Extension(module, state, time);
            state.ChangedAt = time;
            state.Target = target;
        }
    }
}
