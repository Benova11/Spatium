using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// Warp while an appendage moves (UX living-vehicle §7 "Wings or HGA moving cap warp at 4×"): while a solar wing or the high-gain antenna
    /// of the vehicle is between its rest positions, time runs at most at physics warp — the motion is seen, and its reason named
    /// (<c>WarpLimitReason.Wings…</c>, <c>Antenna…</c>). The motion itself is analytic and exact at any
    /// warp (<see cref="DeployableRule"/>); the cap is the player's view of it, not a rule of the step.
    /// </summary>
    public sealed class AppendageWarpCeiling : IWarpCeiling
    {
        readonly UniverseState _universe;
        readonly IPartCatalog _parts;
        readonly SimulationSettings _settings;

        public AppendageWarpCeiling(UniverseState universe, IPartCatalog parts, SimulationSettings settings)
        {
            _universe = universe;
            _parts = parts;
            _settings = settings;
        }

        public bool TryGetCeiling(VehicleState vehicle, out double maxRate, out WarpLimitReason reason)
        {
            maxRate = double.PositiveInfinity;
            reason = WarpLimitReason.None;
            if (vehicle.Situation == Situation.Destroyed)
            {
                return false;
            }

            double time = _universe.Time;
            for (int i = 0; i < vehicle.Parts.Count; i++)
            {
                PartState part = vehicle.Parts[i];
                var modules = _parts.Get(part.DefinitionId).Modules;
                for (int m = 0; m < modules.Count && m < part.Modules.Count; m++)
                {
                    if (modules[m] is IDeployableModule deployable && deployable.DeployTime > 0 && part.Modules[m] is DeployableModuleState state
                        && DeployableRule.TimeToRest(deployable, state, time) > 0)
                    {
                        AppendageKind family = AppendageFamilies.Of(deployable);
                        if (family == AppendageKind.None)
                        {
                            continue;
                        }

                        bool deploying = state.Target == DeployTarget.Deployed;
                        maxRate = _settings.MaxPhysicsWarpRate;
                        reason = family == AppendageKind.Wings
                            ? deploying ? WarpLimitReason.WingsDeploying : WarpLimitReason.WingsStowing
                            : deploying ? WarpLimitReason.AntennaDeploying : WarpLimitReason.AntennaStowing;
                        return true;
                    }
                }
            }

            return false;
        }
    }
}
