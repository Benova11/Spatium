using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Spatium.Gameplay.Flow;
using Spatium.Services.Diagnostics;
using Spatium.Services.Input;

namespace Spatium.Gameplay.Session
{
    /// <summary>
    /// <see cref="ISessionCommands"/> through the game flow, and the session keys that trigger them (F10: revert, UX spec
    /// §5). Revert goes back through <see cref="IGameFlowService"/> rather than resetting state in place: the scene and its
    /// scope are rebuilt, so nothing of this session (input, subscriptions, pooled views, sky bindings) survives it.
    /// </summary>
    public sealed class SessionCommands : ISessionCommands, IFramePresenter
    {
        readonly ISessionInput _input;
        readonly IGameFlowService _flow;
        readonly ILogService _log;
        bool _reverting;

        public SessionCommands(ISessionInput input, IGameFlowService flow, ILogService log)
        {
            _input = input;
            _flow = flow;
            _log = log;
        }

        public void Present(float frameSeconds)
        {
            if (_input.Read().RevertToLaunch)
            {
                RevertToLaunch();
            }
        }

        public void RevertToLaunch()
        {
            if (_reverting)
            {
                return;
            }

            _reverting = true;
            RevertAsync().Forget();
        }

        async UniTaskVoid RevertAsync()
        {
            try
            {
                _log.Info(nameof(SessionCommands), "Reverting to launch.");
                // Not this scope's token: loading the scene destroys this scope, and the load must still complete.
                await _flow.RestartSandboxAsync(CancellationToken.None);
            }
            catch (Exception exception)
            {
                _reverting = false;
                _log.Exception(nameof(SessionCommands), exception);
            }
        }
    }
}
