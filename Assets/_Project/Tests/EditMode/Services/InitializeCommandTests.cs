using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using Spatium.Services.Commands;

namespace Spatium.Tests.EditMode.Services
{
    public sealed class InitializeCommandTests
    {
        sealed class Failing : IAsyncCommand
        {
            public UniTask ExecuteAsync(CancellationToken cancellationToken = default)
                => throw new InvalidOperationException("boom");
        }

        sealed class Cancelling : IAsyncCommand
        {
            readonly CancellationTokenSource _source;

            public Cancelling(CancellationTokenSource source) => _source = source;

            public UniTask ExecuteAsync(CancellationToken cancellationToken = default)
            {
                _source.Cancel();
                return UniTask.CompletedTask;
            }
        }

        sealed class Step : IAsyncCommand
        {
            readonly List<string> _log;
            readonly string _name;

            public Step(string name, List<string> log)
            {
                _name = name;
                _log = log;
            }

            public UniTask ExecuteAsync(CancellationToken cancellationToken = default)
            {
                _log.Add(_name);
                return UniTask.CompletedTask;
            }
        }

        [Test]
        public void Runs_its_steps_in_the_given_order()
        {
            var log = new List<string>();
            var command = new InitializeCommand(new IAsyncCommand[] { new Step("assets", log), new Step("flow", log) });

            command.ExecuteAsync().GetAwaiter().GetResult();

            Assert.That(log, Is.EqualTo(new[] { "assets", "flow" }));
        }
    

        [Test]
        public void Stops_at_the_first_failure()
        {
            var log = new List<string>();
            var command = new InitializeCommand(new IAsyncCommand[] { new Step("a", log), new Failing(), new Step("b", log) });

            Assert.Throws<InvalidOperationException>(() => command.ExecuteAsync().GetAwaiter().GetResult());
            Assert.That(log, Is.EqualTo(new[] { "a" }));
        }

        [Test]
        public void Honours_cancellation_between_steps()
        {
            var log = new List<string>();
            using var source = new CancellationTokenSource();
            var command = new InitializeCommand(new IAsyncCommand[] { new Cancelling(source), new Step("after", log) });

            Assert.Throws<OperationCanceledException>(() => command.ExecuteAsync(source.Token).GetAwaiter().GetResult());
            Assert.That(log, Is.Empty);
        }
    }
}
