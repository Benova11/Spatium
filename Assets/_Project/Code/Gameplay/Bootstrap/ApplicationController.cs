using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Spatium.Gameplay.Flow;
using Spatium.Services.Commands;
using Spatium.Services.Diagnostics;
using Spatium.Services.Runtime;
using VContainer.Unity;

namespace Spatium.Gameplay.Bootstrap
{
    /// <summary>
    /// Owns boot: run the initialise sequence, then hand off to the game flow. Nothing runs in
    /// <c>Awake</c>/<c>Start</c> — startup order is the command list in the composition root (rules Sec.3).
    /// </summary>
    public sealed class ApplicationController : IAsyncStartable
    {
        readonly IInitializeCommand _initialize;
        readonly IGameFlowService _gameFlow;
        readonly IRuntimeEnvironment _environment;
        readonly ILogService _log;

        public ApplicationController(
            IInitializeCommand initialize,
            IGameFlowService gameFlow,
            IRuntimeEnvironment environment,
            ILogService log)
        {
            _initialize = initialize ?? throw new ArgumentNullException(nameof(initialize));
            _gameFlow = gameFlow ?? throw new ArgumentNullException(nameof(gameFlow));
            _environment = environment ?? throw new ArgumentNullException(nameof(environment));
            _log = log ?? throw new ArgumentNullException(nameof(log));
        }

        public async UniTask StartAsync(CancellationToken cancellation)
        {
            if (_environment.IsAutomatedTestSession)
            {
                // The root scope is preloaded in every play session, the test runner's included.
                // Booting here would load the sandbox scene over the runner's own.
                _log.Info(nameof(ApplicationController), "Automated test session — the game does not boot.");
                return;
            }

            try
            {
                await _initialize.ExecuteAsync(cancellation);
                await _gameFlow.EnterStartScreenAsync(cancellation);
            }
            catch (OperationCanceledException)
            {
                // Play mode exited or the app is shutting down. Not a failure.
            }
        }
    }
}
