using System;
using System.Collections.Generic;
using NUnit.Framework;
using Spatium.Services.Flow;

namespace Spatium.Tests.EditMode.Services
{
    public sealed class StateMachineTests
    {
        interface ITestState : IState
        {
        }

        sealed class Recording : ITestState
        {
            readonly List<string> _log;

            public Recording(List<string> log) => _log = log;

            public void OnEnter() => _log.Add("enter");

            public void OnExit() => _log.Add("exit");

            public void Tick(float deltaTime) => _log.Add("tick");
        }

        sealed class Counting : ITestState
        {
            public int Entered;

            public void OnEnter() => Entered++;

            public void OnExit()
            {
            }

            public void Tick(float deltaTime)
            {
            }
        }

        [Test]
        public void Changing_state_exits_the_old_and_enters_the_new()
        {
            var log = new List<string>();
            var machine = new StateMachine<ITestState>();
            machine.Register(new Recording(log));
            machine.Register(new Counting());

            machine.ChangeTo<Recording>();
            machine.Tick(0.1f);
            machine.ChangeTo<Counting>();

            Assert.That(log, Is.EqualTo(new[] { "enter", "tick", "exit" }));
        }

        [Test]
        public void Re_entering_the_current_state_is_a_no_op()
        {
            var machine = new StateMachine<ITestState>();
            var counting = new Counting();
            machine.Register(counting);

            machine.ChangeTo<Counting>();
            machine.ChangeTo<Counting>();

            Assert.That(counting.Entered, Is.EqualTo(1));
        }

        [Test]
        public void Unregistered_state_fails_loudly()
        {
            Assert.Throws<InvalidOperationException>(() => new StateMachine<ITestState>().ChangeTo<Counting>());
        }

        [Test]
        public void Registering_a_state_type_twice_fails_loudly()
        {
            var machine = new StateMachine<ITestState>();
            machine.Register(new Counting());

            Assert.Throws<InvalidOperationException>(() => machine.Register(new Counting()));
        }
    }
}
