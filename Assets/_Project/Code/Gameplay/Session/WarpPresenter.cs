using System.Collections.Generic;
using Spatium.Core.Simulation;
using Spatium.Services.Input;

namespace Spatium.Gameplay.Session
{
    /// <summary>Steps the requested warp rate along the ladder from the player's keys (UX spec §4).</summary>
    public sealed class WarpPresenter : IFramePresenter, IWarpCommands, IWarpLadder
    {
        readonly ISessionInput _input;
        readonly ISimulationClockControl _clock;
        readonly double[] _ladder;
        double _rateBeforePause = 1;

        public WarpPresenter(ISessionInput input, ISimulationClockControl clock, SimulationSettings settings)
        {
            _input = input;
            _clock = clock;

            // The ladder's home is the simulation settings: physics rates, then rails rates.
            _ladder = new double[settings.PhysicsWarpRates.Count + settings.RailsWarpRates.Count];
            for (int i = 0; i < settings.PhysicsWarpRates.Count; i++)
            {
                _ladder[i] = settings.PhysicsWarpRates[i];
            }

            for (int i = 0; i < settings.RailsWarpRates.Count; i++)
            {
                _ladder[settings.PhysicsWarpRates.Count + i] = settings.RailsWarpRates[i];
            }
        }

        public IReadOnlyList<double> Rungs => _ladder;

        public void Present(float frameSeconds)
        {
            SessionInputFrame input = _input.Read();
            if (input.WarpReset)
            {
                SetRate(1);
            }
            else if (input.WarpUp)
            {
                Step(+1);
            }
            else if (input.WarpDown)
            {
                Step(-1);
            }

            if (input.Pause)
            {
                TogglePause();
            }
        }

        public void SetRate(double rate) => _clock.RequestWarpRate(rate);

        public void TogglePause()
        {
            if (_clock.RequestedWarpRate > 0)
            {
                _rateBeforePause = _clock.RequestedWarpRate;
                _clock.RequestWarpRate(0);
            }
            else
            {
                _clock.RequestWarpRate(_rateBeforePause);
            }
        }

        void Step(int direction)
        {
            // Step from the rate in effect, so a press after a limit clamps behaves as the player sees it.
            double current = _clock.WarpRate;
            int index = 0;
            for (int i = 0; i < _ladder.Length; i++)
            {
                if (_ladder[i] <= current)
                {
                    index = i;
                }
            }

            index = System.Math.Clamp(index + direction, 0, _ladder.Length - 1);
            _clock.RequestWarpRate(_ladder[index]);
        }
    }
}
