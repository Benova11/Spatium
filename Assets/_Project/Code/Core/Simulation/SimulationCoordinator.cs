using System;
using System.Collections.Generic;

namespace Spatium.Core.Simulation
{
    /// <summary>
    /// Turns frame time into simulation steps (rules §11.2). Each frame the requested warp is clamped to
    /// <see cref="IWarpLimits.Current"/> (one rule with the HUD; a change publishes <see cref="WarpRateChanged"/>).
    /// <para>Fixed steps (any vehicle off rails, or warp at or below physics warp): frame time × warp goes into an
    /// accumulator, whole fixed steps are taken (at most <see cref="SimulationSettings.MaxStepsPerFrame"/>; excess time is
    /// dropped) and the remainder is carried. The step is the smaller of the fixed step and every phase's
    /// <see cref="ISimulationPhase.MaxStep"/>. Each step runs the phases in the order given, then moves time.</para>
    /// <para>Rails warp (everything on rails per <see cref="IRailsPolicy"/> and warp above physics warp): the frame's whole
    /// warped time is advanced in policy-sized jumps. A jump that ends at a boundary of the active vehicle resets the
    /// requested warp to ×1 and ends the frame; a jump after which something is off rails ends the frame too.</para>
    /// </summary>
    public sealed class SimulationCoordinator : ISimulationCoordinator
    {
        // Guards floor(accumulator / dt) against representation error (e.g. 0.01 + 0.01 landing a hair under 0.02).
        const double StepEpsilon = 1e-9;

        readonly UniverseState _universe;
        readonly IReadOnlyList<ISimulationPhase> _phases;
        readonly SimulationSettings _settings;
        readonly ISimulationClockDriver _clock;
        readonly IRailsPolicy _rails;
        readonly IWarpLimits _limits;
        readonly ISimulationEventSink _events;
        double _accumulator;

        // The step length the last fixed-step frame actually used (the smallest phase MaxStep may undercut the fixed step):
        // the interpolation alpha is a fraction of it, so the render time is too.
        double _stepLength;

        public SimulationCoordinator(
            UniverseState universe,
            IReadOnlyList<ISimulationPhase> phases,
            SimulationSettings settings,
            ISimulationClockDriver clock,
            IRailsPolicy rails,
            IWarpLimits limits,
            ISimulationEventSink events)
        {
            _universe = universe ?? throw new ArgumentNullException(nameof(universe));
            _phases = phases ?? throw new ArgumentNullException(nameof(phases));
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _stepLength = settings.FixedStep;
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            _rails = rails ?? throw new ArgumentNullException(nameof(rails));
            _limits = limits ?? throw new ArgumentNullException(nameof(limits));
            _events = events ?? throw new ArgumentNullException(nameof(events));
        }

        public double InterpolationAlpha { get; private set; } = 1;

        public int StepsLastFrame { get; private set; }

        public double RenderTime => _universe.Time - (1.0 - InterpolationAlpha) * _stepLength;

        public void Advance(double frameSeconds)
        {
            StepsLastFrame = 0;
            if (!(frameSeconds > 0))
            {
                return;
            }

            ApplyWarpRate(System.Math.Min(_clock.RequestedWarpRate, _limits.Current().MaxRate));
            if (_clock.WarpRate > _settings.MaxPhysicsWarpRate && _rails.AllOnRails(_universe))
            {
                AdvanceOnRails(frameSeconds * _clock.WarpRate);
                return;
            }

            AdvanceFixedSteps(frameSeconds * _clock.WarpRate);
        }

        void AdvanceFixedSteps(double warpedSeconds)
        {
            double dt = StepLength();
            _stepLength = dt;
            _accumulator += warpedSeconds;
            long due = (long)System.Math.Floor(_accumulator / dt + StepEpsilon);
            int steps = (int)System.Math.Min(due, _settings.MaxStepsPerFrame);
            for (int i = 0; i < steps; i++)
            {
                TakeStep(dt);
            }

            // Steps over the cap are dropped (warp that cannot be honoured), only the fraction is carried.
            _accumulator = System.Math.Max(0, _accumulator - due * dt);
            StepsLastFrame = steps;
            InterpolationAlpha = System.Math.Min(_accumulator / dt, 1.0);
        }

        void AdvanceOnRails(double warpedSeconds)
        {
            double remaining = warpedSeconds;
            int jumps = 0;
            while (remaining > 0 && jumps < _settings.MaxStepsPerFrame)
            {
                RailsJump next = _rails.NextJump(_universe, remaining);
                double dt = System.Math.Min(next.Duration, remaining);
                if (!(dt > 0))
                {
                    break;
                }

                var context = new StepContext(_universe.Time, dt, _universe.StepCount);
                _rails.Jump(_universe, in context);
                _universe.AdvanceBy(dt);
                remaining -= dt;
                jumps++;

                if (next.DropsWarp && next.Duration <= dt)
                {
                    _clock.OverrideRequestedWarpRate(1);
                    ApplyWarpRate(1);
                    break;
                }

                if (!_rails.AllOnRails(_universe))
                {
                    break;
                }
            }

            _accumulator = 0;
            StepsLastFrame = jumps;
            // A jump leaves no remainder to interpolate across: the current state is the one to draw.
            InterpolationAlpha = 1;
        }

        void TakeStep(double dt)
        {
            var context = new StepContext(_universe.Time, dt, _universe.StepCount);
            for (int p = 0; p < _phases.Count; p++)
            {
                _phases[p].Step(_universe, in context);
            }

            _universe.AdvanceFixedStep(dt);
        }

        double StepLength()
        {
            double dt = _settings.FixedStep;
            for (int p = 0; p < _phases.Count; p++)
            {
                dt = System.Math.Min(dt, _phases[p].MaxStep);
            }

            return dt;
        }

        void ApplyWarpRate(double rate)
        {
            double previous = _clock.WarpRate;
            if (rate.Equals(previous))
            {
                return;
            }

            _clock.SetEffectiveWarpRate(rate);
            _events.Publish(new WarpRateChanged(_universe.Time, previous, rate));
        }
    }
}
