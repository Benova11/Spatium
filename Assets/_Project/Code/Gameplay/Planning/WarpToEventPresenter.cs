using System.Collections.Generic;
using Spatium.Core.Planning;
using Spatium.Core.Simulation;
using Spatium.Gameplay.Session;
using Spatium.Services.Input;

namespace Spatium.Gameplay.Planning
{
    /// <summary>
    /// <see cref="IWarpToEvent"/>: on <c>;</c> it asks Core's <see cref="INextEventQuery"/> for the next event and its safe
    /// arrival time, then each frame requests the highest rung that cannot carry the clock past the arrival within
    /// <see cref="ArrivalFrames"/> frames — so it steps down the ladder as the event nears and arrives at ×1 (the warp limits
    /// still apply in Core; node ignitions and reference changes are also clamped there exactly). A warp request it did not
    /// make (the player's keys, Core's own drop at an event) ends it. It reads <c>;</c> itself, in both views.
    /// </summary>
    public sealed class WarpToEventPresenter : IFramePresenter, IWarpToEvent
    {
        /// <summary>Frames of margin between the clock and the arrival at the chosen rung.</summary>
        const double ArrivalFrames = 3.0;

        readonly INextEventQuery _events;
        readonly IUniverseReader _universe;
        readonly IWarpCommands _warp;
        readonly IWarpLadder _ladder;
        readonly ISimulationClockControl _clock;
        readonly IPlanningInput _keys;
        double _requested;

        public WarpToEventPresenter(INextEventQuery events, IUniverseReader universe, IWarpCommands warp, IWarpLadder ladder, ISimulationClockControl clock,
            IPlanningInput keys)
        {
            _keys = keys;
            _events = events;
            _universe = universe;
            _warp = warp;
            _ladder = ladder;
            _clock = clock;
        }

        public bool IsActive { get; private set; }

        public NextEvent Target { get; private set; }

        public bool Engage()
        {
            if (!_events.TryGetNext(_universe.ActiveVehicleId, out NextEvent next) || next.ArrivalTime <= _universe.Time)
            {
                return false;
            }

            Target = next;
            IsActive = true;
            _requested = double.NaN;
            return true;
        }

        public void Cancel() => IsActive = false;

        public void Present(float frameSeconds)
        {
            if (_keys.Read().WarpToEvent)
            {
                // ; in either view (planning UX §9): pressed again while warping, it starts over at the (same or next) event.
                Engage();
            }

            if (!IsActive)
            {
                return;
            }

            double requested = _clock.RequestedWarpRate;
            bool paused = requested <= 0;
            if (!paused && !double.IsNaN(_requested) && requested != _requested)
            {
                // Someone else changed the warp (the player, or Core dropping at an event): stop here.
                IsActive = false;
                return;
            }

            double remaining = Target.ArrivalTime - _universe.Time;
            if (remaining <= 0)
            {
                _warp.SetRate(1);
                IsActive = false;
                return;
            }

            double rate = Rate(remaining, System.Math.Max(frameSeconds, 1e-3f));
            if (paused)
            {
                return;
            }

            if (rate != requested)
            {
                _warp.SetRate(rate);
            }

            _requested = rate;
        }

        /// <summary>The highest rung that covers no more than the remaining time in <see cref="ArrivalFrames"/> frames; ×1 at least.</summary>
        double Rate(double remaining, double frameSeconds)
        {
            IReadOnlyList<double> rungs = _ladder.Rungs;
            double best = 1.0;
            for (int i = 0; i < rungs.Count; i++)
            {
                if (rungs[i] * frameSeconds * ArrivalFrames <= remaining && rungs[i] > best)
                {
                    best = rungs[i];
                }
            }

            return best;
        }
    }
}
