using Spatium.Core.Math;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// Powered explicit guidance (UPFG-lite; flight-dynamics brief §A): linear-tangent steering to a target orbit over a
    /// list of stages, corrected every cycle. Pure: everything it remembers is in the <see cref="PoweredGuidanceMemory"/> the
    /// caller carries; no allocations. The ascent program runs it after the open-loop gravity turn; node burns can run it
    /// with another target later.
    /// </summary>
    public interface IPoweredGuidance
    {
        /// <summary>
        /// Starts a burn: the plane normal frozen as r × v, r_d on the target radius over the vehicle, v_go = v_t·î_downrange − v,
        /// then one corrector cycle (<see cref="Cycle"/>). <paramref name="stageIndex"/> is the vehicle's stage index now.
        /// </summary>
        PoweredGuidanceMemory Start(in NavigationState navigation, in PoweredTarget target, BurnStage[] stages, int count, int stageIndex);

        /// <summary>
        /// One corrector cycle (the brief's steps 1–8): v_go from the sensed Δv, t_go and the thrust integrals over the stages,
        /// the steering (λ, λ̇), the thrust-turning corrections, gravity over the remaining burn through the gravity model,
        /// the new target and v_go; then the convergence test, the insertion-mode triggers (<see cref="InsertionMode.Auto"/>)
        /// and the terminal freeze. A non-finite or non-positive t_go leaves the solution unconverged.
        /// </summary>
        PoweredGuidanceMemory Cycle(in PoweredGuidanceMemory memory, in NavigationState navigation, in PoweredTarget target, BurnStage[] stages, int count);

        /// <summary>Step 1 alone (the terminal freeze and staging gaps): v_go less the Δv sensed since the last cycle; t_go falls with time.</summary>
        PoweredGuidanceMemory Sense(in PoweredGuidanceMemory memory, in NavigationState navigation);

        /// <summary>
        /// A stage lit (the vehicle's stage index is now <paramref name="stageIndex"/>): the solution must converge again for
        /// two cycles before it is steered on, and the convergence clock restarts.
        /// </summary>
        PoweredGuidanceMemory Ignited(in PoweredGuidanceMemory memory, in PoweredTarget target, double time, int stageIndex);

        /// <summary>True when the solution may be steered on: the last <see cref="PoweredTarget.ConvergedCycles"/> cycles converged (or the steering is frozen).</summary>
        bool IsConverged(in PoweredGuidanceMemory memory, in PoweredTarget target);

        /// <summary>The thrust direction at <paramref name="time"/>: unit(λ + λ̇(t − t_λ)).</summary>
        Vector3d Steering(in PoweredGuidanceMemory memory, double time);
    }
}
