namespace Spatium.Core.Simulation
{
    /// <summary>The only thing that moves simulation time. The engine side calls <see cref="Advance"/> once per frame.</summary>
    public interface ISimulationCoordinator
    {
        /// <summary>Advances the simulation by one frame of real time (seconds), scaled by the warp rate.</summary>
        void Advance(double frameSeconds);

        /// <summary>
        /// The fraction of a fixed step left in the accumulator after the last <see cref="Advance"/>, in [0, 1): the
        /// render side interpolates each vehicle from its previous to its current state by this amount.
        /// </summary>
        double InterpolationAlpha { get; }

        /// <summary>How many steps (or rails jumps) the last <see cref="Advance"/> took (diagnostics).</summary>
        /// <summary>
        /// The simulation time the interpolated state stands for: <c>Time − (1 − alpha) × step</c> after fixed
        /// steps, and the current time after an on-rails jump. Everything presented in a frame (bodies, sites,
        /// the sky) must be evaluated at this time, or it will not line up with the interpolated vehicles.
        /// </summary>
        double RenderTime { get; }

        int StepsLastFrame { get; }
    }
}
