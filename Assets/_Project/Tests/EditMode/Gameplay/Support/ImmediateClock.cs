using Spatium.Core.Simulation;

namespace Spatium.Tests.EditMode.Gameplay.Support
{
    /// <summary>Test double: a clock whose effective rate is the requested one (no limits), as the coordinator applies it.</summary>
    public sealed class ImmediateClock : ISimulationClockControl
    {
        public double Time => 0;
        public double WarpRate => RequestedWarpRate;
        public double RequestedWarpRate { get; private set; } = 1;

        public void RequestWarpRate(double rate) => RequestedWarpRate = rate;
    }
}
