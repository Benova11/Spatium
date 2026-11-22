using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// When staging still has work for a fixed step (pure; the rails handoff keeps such a vehicle off rails). A controller asks for
    /// one more stage by sending <see cref="VehicleCommands.LastStageRequestCount"/> + 1 in <see cref="ControlInput.StageRequestCount"/>;
    /// the staging rules (<see cref="IStagingRules"/>) act on it in the Control phase. A request beyond the last stage holds nothing
    /// off rails.
    /// </summary>
    public static class StageRequests
    {
        /// <summary>
        /// True when <paramref name="input"/> asks for a stage the vehicle has not consumed and a stage is left, or a staging pair still
        /// owes its ignition, or a lift-off waits to release the stage below.
        /// </summary>
        public static bool IsPending(in ControlInput input, VehicleState vehicle) =>
            (input.StageRequestCount > vehicle.Commands.LastStageRequestCount || vehicle.Staging.PairActivation >= 0 || vehicle.Staging.ReleaseActivation >= 0)
            && vehicle.CurrentStage < vehicle.Stages.Count;
    }
}
