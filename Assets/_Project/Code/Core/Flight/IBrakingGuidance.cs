namespace Spatium.Core.Flight
{
    /// <summary>
    /// BRAKING's guidance (flight-dynamics brief §D, BRAKE; <see cref="BrakingGuidance"/>): constant-thrust linear-tangent steering
    /// to the high gate's altitude and velocity with the downrange left free; the downrange is met by the PDI timing and a throttle
    /// trim. Pure: the solution is the <see cref="PoweredGuidanceMemory"/> the caller carries.
    /// </summary>
    public interface IBrakingGuidance
    {
        /// <summary>
        /// A solution converged at one state (no thrust between cycles): from <paramref name="warm"/> when it is a running solution,
        /// else afresh; at most <see cref="BrakingGuidanceSettings.SolveCycles"/> cycles. The PDI predictor and the ARMED hold use it.
        /// </summary>
        PoweredGuidanceMemory Solve(in PoweredGuidanceMemory warm, in NavigationState navigation, in BrakingGate gate, in BurnStage stage);

        /// <summary>
        /// One corrector cycle in flight; once frozen (t_go under the freeze time) the sensed Δv only. Its convergence is re-checked
        /// every cycle (<see cref="PoweredGuidanceMemory.HasConverged"/> clears on an unusable solution, <see cref="IsUsable"/>).
        /// </summary>
        PoweredGuidanceMemory Cycle(in PoweredGuidanceMemory memory, in NavigationState navigation, in BrakingGate gate, in BurnStage stage);

        /// <summary>True when the solution may be steered on.</summary>
        bool IsConverged(in PoweredGuidanceMemory memory);

        /// <summary>False for a diverged solution: a non-finite or negative time-to-go, or non-finite steering.</summary>
        bool IsUsable(in PoweredGuidanceMemory memory);

        /// <summary>The thrust direction at <paramref name="time"/> (unit, inertial).</summary>
        Math.Vector3d Steering(in PoweredGuidanceMemory memory, double time);

        /// <summary>
        /// The downrange miss, m: the arc (at the gate's radius, about the approach plane's normal) from the predicted cut-off point to
        /// the gate (+ = the burn would stop short of the gate, − = past it).
        /// </summary>
        double Miss(in PoweredGuidanceMemory memory, in BrakingGate gate);

        /// <summary>
        /// The throttle that removes <paramref name="miss"/> (unclamped): the braking distance at constant thrust is ∝ 1/thrust, so
        /// θ' = θ·D/(D + miss) with D the downrange distance left to the predicted cut-off.
        /// </summary>
        double TrimmedThrottle(double throttle, double miss, in PoweredGuidanceMemory memory, in NavigationState navigation, in BrakingGate gate);
    }
}
