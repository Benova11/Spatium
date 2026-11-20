using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// The stage-request rule, one home (pure). A controller (pilot or guidance) asks for one more stage by sending
    /// <see cref="VehicleCommands.LastStageRequestCount"/> + 1 in <see cref="ControlInput.StageRequestCount"/>; the Control
    /// phase fires one stage per step while a request is pending and counts a request consumed only when the activation
    /// succeeds. A request beyond the last stage stays pending harmlessly (nothing to fire, it holds nothing off rails).
    /// </summary>
    public static class StageRequests
    {
        /// <summary>True when <paramref name="input"/> asks for a stage the vehicle has not consumed and a stage is left.</summary>
        public static bool IsPending(in ControlInput input, VehicleState vehicle) =>
            input.StageRequestCount > vehicle.Commands.LastStageRequestCount && vehicle.CurrentStage < vehicle.Stages.Count;
    }
}
