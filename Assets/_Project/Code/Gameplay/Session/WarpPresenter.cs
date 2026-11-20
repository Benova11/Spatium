using System.Collections.Generic;
using Spatium.Core.Simulation;
using Spatium.Services.Input;

namespace Spatium.Gameplay.Session
{
    /// <summary>Steps the requested warp rate along the ladder from the player's keys (UX spec §4).</summary>
    public sealed class WarpPresenter : IFramePresenter, IWarpCommands, IWarpLadder
    {
        // UX spec §4. Physics rates, then rails rates.
        static readonly double[] Ladder = { 1, 2, 4, 10, 50, 100, 1000, 10000, 100000, 1000000 };

        readonly ISessionInput _input;
        readonly ISimulationClockControl _clock;
        double _rateBeforePause = 1;

        public WarpPresenter(ISessionInput input, ISimulationClockControl clock)
        {
            _input = input;
            _clock = clock;
        }

        public IReadOnlyList<double> Rungs => Ladder;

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
            for (int i = 0; i < Ladder.Length; i++)
            {
                if (Ladder[i] <= current)
                {
                    index = i;
                }
            }

            index = System.Math.Clamp(index + direction, 0, Ladder.Length - 1);
            _clock.RequestWarpRate(Ladder[index]);
        }
    }
}
