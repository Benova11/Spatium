namespace Spatium.Core.Simulation
{
    /// <summary>The warp rate in effect changed (a request, or the physics-warp cap engaging).</summary>
    public readonly struct WarpRateChanged
    {
        public WarpRateChanged(double time, double from, double to)
        {
            Time = time;
            From = from;
            To = to;
        }

        public double Time { get; }
        public double From { get; }
        public double To { get; }
    }
}
