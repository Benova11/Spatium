using System.Collections.Generic;
using Spatium.Core.Simulation;
using Spatium.Services.Input;

namespace Spatium.Gameplay.Session
{
    /// <summary>
    /// Steps the requested warp rate along the ladder from the player's keys (UX spec §4). Pause is a toggle that
    /// remembers the rate it paused; while paused, warp keys and commands change that remembered rate and the clock stays
    /// paused until the pause key is pressed again.
    /// </summary>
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
            PhysicsRungCount = settings.PhysicsWarpRates.Count;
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

        public int PhysicsRungCount { get; }

        bool Paused => _clock.RequestedWarpRate <= 0;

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

        public void SetRate(double rate)
        {
            if (rate <= 0)
            {
                if (!Paused)
                {
                    TogglePause();
                }

                return;
            }

            if (Paused)
            {
                _rateBeforePause = rate;
                return;
            }

            _clock.RequestWarpRate(rate);
        }

        public void TogglePause()
        {
            if (Paused)
            {
                _clock.RequestWarpRate(_rateBeforePause);
            }
            else
            {
                _rateBeforePause = _clock.RequestedWarpRate;
                _clock.RequestWarpRate(0);
            }
        }

        void Step(int direction)
        {
            // Running: step from the rate in effect, so a press after a limit clamps behaves as the player sees it.
            // Paused: step the remembered rate, and stay paused.
            double current = Paused ? _rateBeforePause : _clock.WarpRate;
            int index = 0;
            for (int i = 0; i < _ladder.Length; i++)
            {
                if (_ladder[i] <= current)
                {
                    index = i;
                }
            }

            index = System.Math.Clamp(index + direction, 0, _ladder.Length - 1);
            SetRate(_ladder[index]);
        }
    }
}
