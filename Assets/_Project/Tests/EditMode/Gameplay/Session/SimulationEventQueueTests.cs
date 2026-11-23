using System.Collections.Generic;
using NUnit.Framework;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Session;
using Spatium.Tests.EditMode.Gameplay.Support;

namespace Spatium.Tests.EditMode.Gameplay.Session
{
    /// <summary>
    /// Simulation events leave Core mid-step but reach subscribers only after it (rules §5): queued during
    /// <c>Advance</c>, flushed by the loop before the presenters, in the order raised across event types.
    /// </summary>
    public sealed class SimulationEventQueueTests
    {
        static readonly VehicleId A = new VehicleId(1), B = new VehicleId(2);

        List<object> _published;
        MessagePipeSimulationEvents _events;

        [SetUp]
        public void SetUp()
        {
            _published = new List<object>();
            _events = new MessagePipeSimulationEvents(
                new RecordingPublisher<VehicleCreated>(_published), new RecordingPublisher<VehicleDestroyed>(_published),
                new RecordingPublisher<StageSeparated>(_published), new RecordingPublisher<EngineStateChanged>(_published),
                new RecordingPublisher<SituationChanged>(_published), new RecordingPublisher<WarpRateChanged>(_published),
                new RecordingPublisher<ReferenceBodyChanged>(_published), new RecordingPublisher<PartBroken>(_published),
                new RecordingPublisher<TouchedDown>(_published), new RecordingPublisher<TouchdownAssessed>(_published),
                new RecordingPublisher<Spatium.Core.VehicleSystems.VehicleSystemEvent>(_published));
        }

        [Test]
        public void Events_are_published_on_flush_in_the_order_raised_across_types()
        {
            ISimulationEventSink sink = _events;
            var raised = new object[]
            {
                new SituationChanged(1, A, Situation.Prelaunch, Situation.Flying),
                new StageSeparated(2, A, B, 7),
                new VehicleCreated(2, B, A),
                new SituationChanged(3, B, Situation.Flying, Situation.Coasting),
                new WarpRateChanged(4, 1, 4),
                new TouchedDown(5, B, 3),
                new VehicleDestroyed(6, B, default, 30),
            };

            sink.Publish((SituationChanged)raised[0]);
            sink.Publish((StageSeparated)raised[1]);
            sink.Publish((VehicleCreated)raised[2]);
            sink.Publish((SituationChanged)raised[3]);
            sink.Publish((WarpRateChanged)raised[4]);
            sink.Publish((TouchedDown)raised[5]);
            sink.Publish((VehicleDestroyed)raised[6]);
            Assert.That(_published, Is.Empty, "nothing is published while the step raises events");

            _events.Flush();
            Assert.That(_published, Is.EqualTo(raised), "one publish per event, in raised order across types");

            _events.Flush();
            Assert.That(_published.Count, Is.EqualTo(raised.Length), "a flush empties the queue");
        }

        [Test]
        public void The_queue_holds_more_events_than_its_initial_capacity_in_order()
        {
            ISimulationEventSink sink = _events;
            var raised = new List<object>();
            for (int i = 0; i < 100; i++)
            {
                var warp = new WarpRateChanged(i, i, i + 1);
                var situation = new SituationChanged(i, A, Situation.Flying, Situation.Coasting);
                sink.Publish(warp);
                sink.Publish(situation);
                raised.Add(warp);
                raised.Add(situation);
            }

            _events.Flush();
            Assert.That(_published, Is.EqualTo(raised));
        }

        [Test]
        public void The_loop_publishes_after_the_step_and_before_the_presenters()
        {
            ISimulationEventSink sink = _events;
            int publishedDuringStep = -1, publishedBeforePresenters = -1;
            var coordinator = new ScriptedCoordinator(() =>
            {
                sink.Publish(new VehicleCreated(0, A, A));
                sink.Publish(new SituationChanged(0, A, Situation.Prelaunch, Situation.Flying));
                publishedDuringStep = _published.Count;
            });
            var presenter = new ScriptedPresenter(() => publishedBeforePresenters = _published.Count);
            var frame = new FixedFrameTime();
            var loop = new SandboxLoop(coordinator, _events, frame, frame, new FramePresenterOrder(presenter));

            loop.Tick();

            Assert.That(publishedDuringStep, Is.EqualTo(0), "no subscriber runs inside the step");
            Assert.That(publishedBeforePresenters, Is.EqualTo(2), "the step's events are out before the first presenter runs");
        }
    }
}
