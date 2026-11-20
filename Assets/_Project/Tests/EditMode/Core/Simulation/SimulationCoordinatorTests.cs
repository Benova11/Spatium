using NUnit.Framework;
using Spatium.Core.Simulation;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Core.Simulation
{
    public sealed class SimulationCoordinatorTests
    {
        sealed class CountingPhase : ISimulationPhase
        {
            public CountingPhase(double maxStep)
            {
                MaxStep = maxStep;
            }

            public double MaxStep { get; }
            public int Steps { get; private set; }
            public double LastDeltaTime { get; private set; }

            public void Step(UniverseState universe, in StepContext context)
            {
                Steps++;
                LastDeltaTime = context.DeltaTime;
            }
        }

        /// <summary>Always physics warp (pairs with <see cref="NullRailsPolicy"/>).</summary>
        sealed class PhysicsWarpLimits : IWarpLimits
        {
            readonly SimulationSettings _settings;

            public PhysicsWarpLimits(SimulationSettings settings)
            {
                _settings = settings;
            }

            public WarpLimit Current() => new WarpLimit(_settings.MaxPhysicsWarpRate, WarpLimitReason.EngineFiring, default, default);
        }

        sealed class Rig
        {
            public Rig(double phaseMaxStep = double.PositiveInfinity)
            {
                Phase = new CountingPhase(phaseMaxStep);
                Clock = new SimulationClock(Universe, Settings);
                Coordinator = new SimulationCoordinator(Universe, new ISimulationPhase[] { Phase }, Settings, Clock, new NullRailsPolicy(), new PhysicsWarpLimits(Settings), Events);
            }

            public UniverseState Universe { get; } = new UniverseState();
            public SimulationSettings Settings { get; } = SimulationSettings.Default;
            public RecordingEventSink Events { get; } = new RecordingEventSink();
            public CountingPhase Phase { get; }
            public SimulationClock Clock { get; }
            public SimulationCoordinator Coordinator { get; }
        }

        [Test]
        public void Accumulator_takes_floor_of_elapsed_over_step_and_carries_the_remainder()
        {
            var rig = new Rig();
            double dt = rig.Settings.FixedStep;
            // Frame times that never land the running total on a step boundary.
            double[] frames = { 0.0167, 0.0331, 0.0053, 0.0417, 0.0089, 0.0601, 0.0123, 0.0274, 0.0007, 0.0333 };
            double elapsed = 0;
            for (int round = 0; round < 20; round++)
            {
                foreach (double frame in frames)
                {
                    rig.Coordinator.Advance(frame);
                    elapsed += frame;
                    long expected = (long)System.Math.Floor(elapsed / dt);
                    Assert.That(rig.Phase.Steps, Is.EqualTo(expected), $"after {elapsed} s");
                    Assert.That(rig.Coordinator.InterpolationAlpha, Is.EqualTo((elapsed - expected * dt) / dt).Within(1e-6));
                }
            }

            Assert.That(rig.Universe.Time, Is.EqualTo(rig.Phase.Steps * dt).Within(1e-9));
            Assert.That(rig.Universe.StepCount, Is.EqualTo(rig.Phase.Steps));
        }

        [Test]
        public void Fixed_step_time_stays_exact_at_the_game_epoch_over_a_million_steps()
        {
            // t += 0.02 against t ≈ 1e9 s rounds every step (ulp 1.2e-7 s): ~0.02 s lost over 10⁶ steps. The time is
            // T₀ + N·h instead, exact to the last bit, and a rails jump only rebases it.
            const int n = 1_000_000;
            var rig = new Rig();
            double h = rig.Settings.FixedStep;
            rig.Universe.Restore(TestBodies.GameEpoch, 0, 0);
            for (int i = 0; i < n; i++)
            {
                rig.Coordinator.Advance(h);
            }

            Assert.That(rig.Phase.Steps, Is.EqualTo(n));
            Assert.That(rig.Universe.Time, Is.EqualTo(TestBodies.GameEpoch + n * h).Within(1e-9));

            double jumped = rig.Universe.Time + 12345.678;
            rig.Universe.AdvanceBy(12345.678);
            for (int i = 0; i < n; i++)
            {
                rig.Universe.AdvanceFixedStep(h);
            }

            Assert.That(rig.Universe.Time, Is.EqualTo(jumped + n * h).Within(1e-9));
        }

        [Test]
        public void Steps_per_frame_are_capped_and_the_excess_is_dropped_not_queued()
        {
            var rig = new Rig();
            double dt = rig.Settings.FixedStep;

            rig.Coordinator.Advance(1.0); // 50 steps due
            Assert.That(rig.Coordinator.StepsLastFrame, Is.EqualTo(rig.Settings.MaxStepsPerFrame));

            rig.Coordinator.Advance(0.5 * dt);
            Assert.That(rig.Coordinator.StepsLastFrame, Is.EqualTo(0), "the dropped steps do not come back");
            Assert.That(rig.Universe.Time, Is.EqualTo(rig.Settings.MaxStepsPerFrame * dt).Within(1e-12));
        }

        [Test]
        public void The_step_is_the_smallest_phase_max_step()
        {
            var rig = new Rig(0.01);
            rig.Coordinator.Advance(0.0505);
            Assert.That(rig.Phase.Steps, Is.EqualTo(5));
            Assert.That(rig.Phase.LastDeltaTime, Is.EqualTo(0.01));
            // 0.0005 s carried = half a 0.01 s step: the render time lags by the other half of the step actually taken.
            Assert.That(rig.Coordinator.InterpolationAlpha, Is.EqualTo(0.05).Within(1e-9));
            Assert.That(rig.Universe.Time - rig.Coordinator.RenderTime, Is.EqualTo(0.95 * 0.01).Within(1e-9));
        }

        [Test]
        public void Warp_is_capped_at_physics_warp_while_off_rails()
        {
            var rig = new Rig();
            rig.Clock.RequestWarpRate(10);
            rig.Coordinator.Advance(0.051); // × 4 → 0.204 s → 10 steps

            Assert.That(rig.Clock.WarpRate, Is.EqualTo(rig.Settings.MaxPhysicsWarpRate));
            Assert.That(rig.Phase.Steps, Is.EqualTo(10));
            Assert.That(rig.Events.Warps.Count, Is.EqualTo(1));
            Assert.That(rig.Events.Warps[0].To, Is.EqualTo(rig.Settings.MaxPhysicsWarpRate));
        }
    }
}
