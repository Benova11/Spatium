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

        /// <summary>
        /// The design-time entry point: the same figures for a vehicle that is not in the universe (the assembly screen's
        /// vehicle built from a design), each stage's engines at the pressure <paramref name="ambient"/> gives for it. Fills
        /// <paramref name="into"/> as <see cref="Compute(VehicleId, StageSummary[])"/> does.
        /// </summary>
        int Compute(VehicleState vehicle, IStageAmbient ambient, StageSummary[] into);

        /// <summary>
        /// The design-time burnout: drains <paramref name="vehicle"/>'s tanks (a detached vehicle the caller owns) as the
        /// stages <see cref="Compute(VehicleState, IStageAmbient, StageSummary[])"/> plays forward burn them, through every
        /// propulsive stage lit at or before activation <paramref name="lastActivation"/> — the same pooled burn, so the
        /// drained vehicle's mass less what those activations drop is <see cref="StageSummary.MassAtBurnout"/>. Each
        /// (section, resource) pool's remainder is shared over its tanks in proportion to their content. Parts are not removed.
        /// </summary>
        void DrainThrough(VehicleState vehicle, int lastActivation);

        /// <summary>
        /// For each part of <paramref name="vehicle"/> (parallel to its part list), the activation that drops it (fires the
        /// decoupler cutting its section off); <see cref="int.MaxValue"/> when never. A shell jettisoned inside a burn is
        /// reported at that burn's ignition, as the stages are figured (<see cref="StageStack"/>'s rule). <paramref name="into"/>
        /// holds at least the part count.
        /// </summary>
        void DropActivations(VehicleState vehicle, int[] into);
    }
}
