using System.Collections.Generic;
using NUnit.Framework;
using Spatium.Services.Flow;
using Spatium.Services.Time;

namespace Spatium.Tests.EditMode.Services
{
    public sealed class StateMachineManagerTests
    {
        sealed class FixedTime : ITimeProvider
        {
            public float DeltaTime => 0.5f;

            public float UnscaledDeltaTime => 0.5f;

            public double RealtimeSinceStartup => 0d;

            public int FrameCount => 0;
        }

        sealed class Machine : ITickableStateMachine
        {
            public readonly List<float> Ticks = new();
            public System.Action OnTick;

            public void Tick(float deltaTime)
            {
                Ticks.Add(deltaTime);
                OnTick?.Invoke();
            }
        }

        [Test]
        public void Ticks_every_machine_with_the_frame_delta()
        {
            var manager = new StateMachineManager(new FixedTime());
            var a = new Machine();
            var b = new Machine();
            manager.Add(a);
            manager.Add(b);

            manager.Tick();

            Assert.That(a.Ticks, Is.EqualTo(new[] { 0.5f }));
            Assert.That(b.Ticks, Is.EqualTo(new[] { 0.5f }));
        }

        [Test]
        public void Changes_made_during_a_tick_apply_after_it()
        {
            var manager = new StateMachineManager(new FixedTime());
            var first = new Machine();
            var second = new Machine();
            var added = new Machine();
            first.OnTick = () =>
            {
                manager.Remove(second);
                manager.Add(added);
            };
            manager.Add(first);
            manager.Add(second);

            manager.Tick();
            Assert.That(second.Ticks, Has.Count.EqualTo(1), "a removal mid-tick must not skip a machine this tick");
            Assert.That(added.Ticks, Is.Empty, "an add mid-tick joins from the next tick");

            manager.Tick();
            Assert.That(second.Ticks, Has.Count.EqualTo(1));
            Assert.That(added.Ticks, Has.Count.EqualTo(1));
        }
    }
}
