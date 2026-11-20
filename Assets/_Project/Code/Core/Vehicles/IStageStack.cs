namespace Spatium.Core.Vehicles
{
    /// <summary>
    /// The one home for per-stage figures (rules §9): the vehicle's remaining propulsive stages in firing order, each
    /// with its Δv, burn time and propellant fraction. Allocation-free once warm.
    /// </summary>
    public interface IStageStack
    {
        /// <summary>
        /// Fills <paramref name="into"/> with the vehicle's propulsive stages, the current one (engines lit before: running,
        /// shut down or spent — if any) first, then in activation order; returns how many were written (at most <c>into.Length</c>). 0 for an unknown vehicle.
        /// </summary>
        int Compute(VehicleId vehicle, StageSummary[] into);

        /// <summary>
        /// The vehicle's whole remaining vacuum Δv, m/s: the sum over its stages that can still fire
        /// (<see cref="StageSummary.CanFire"/>; an unbounded stage, with nothing left to push, is left out). 0 for none.
        /// </summary>
        double TotalDeltaV(VehicleId vehicle);

        /// <summary>The activation index whose list holds <paramref name="partInstanceId"/>; −1 for none.</summary>
        int ActivationOf(VehicleId vehicle, int partInstanceId);

        /// <summary>What the next activation does; <see cref="StageActivation.Index"/> −1 when none is left.</summary>
        StageActivation Next(VehicleId vehicle);
    }
}
