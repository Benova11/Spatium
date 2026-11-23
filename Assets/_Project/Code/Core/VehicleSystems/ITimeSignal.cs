namespace Spatium.Core.VehicleSystems
{
    /// <summary>A piecewise-constant state of time (sunlit or not, the link tier) whose changes a <see cref="TransitionSearch"/> finds.</summary>
    public interface ITimeSignal
    {
        /// <summary>The state at <paramref name="time"/> (any int; only changes matter).</summary>
        int StateAt(double time);
    }
}
