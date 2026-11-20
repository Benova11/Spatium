using Spatium.Core.Math;

namespace Spatium.Core.Simulation
{
    /// <summary>
    /// The session's clock. Time is the universe's own (<see cref="UniverseState.Time"/>), so a loaded save carries it;
    /// only the coordinator moves it. Warp starts at ×1.
    /// </summary>
    public sealed class SimulationClock : ISimulationClockControl, ISimulationClockDriver
    {
        readonly UniverseState _universe;
        readonly SimulationSettings _settings;

        public SimulationClock(UniverseState universe, SimulationSettings settings)
        {
            _universe = universe;
            _settings = settings;
            RequestedWarpRate = 1;
            WarpRate = 1;
        }

        public double Time => _universe.Time;

        public double WarpRate { get; private set; }

        public double RequestedWarpRate { get; private set; }

        public void RequestWarpRate(double rate)
        {
            RequestedWarpRate = double.IsNaN(rate) ? 0 : MathD.Clamp(rate, 0, _settings.MaxWarpRate);
        }

        public void OverrideRequestedWarpRate(double rate)
        {
            RequestWarpRate(rate);
        }

        public void SetEffectiveWarpRate(double rate)
        {
            WarpRate = rate;
        }
    }
}
