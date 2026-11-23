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
        readonly ISessionRequestSource _request;
        bool _reverting;

        public SessionCommands(ISessionInput input, IGameFlowService flow, ILogService log, ISessionRequestSource request)
        {
            _input = input;
            _flow = flow;
            _log = log;
            _request = request;
        }

        public bool CameFromAssembly => _request.CurrentSession?.ReturnToAssembly.Kind == AssemblyOpenKind.Design;

        /// <summary>F10 is <see cref="RevertKeyPresenter"/>'s (it loads the launch autosave first, S6 T6); the scene restart stays here.</summary>
        public void Present(float frameSeconds)
        {
        }

        public void RevertToLaunch()
        {
            if (_reverting)
            {
                return;
            }

            _reverting = true;
            RevertAsync("Reverting to launch.", _flow.RestartSandboxAsync).Forget();
        }

        public void RevertToAssembly()
        {
            if (_reverting)
            {
                return;
            }

            _reverting = true;
            RevertAsync("Reverting to assembly.", _flow.RevertToAssemblyAsync).Forget();
        }

        public void ExitToEntry()
        {
            if (_reverting)
            {
                return;
            }

            _reverting = true;
            RevertAsync("Leaving the flight for the entry screen.", _flow.EnterEntryAsync).Forget();
        }

        async UniTaskVoid RevertAsync(string message, Func<CancellationToken, UniTask<bool>> move)
        {
            try
            {
                _log.Info(nameof(SessionCommands), message);
                // Not this scope's token: loading the scene destroys this scope, and the load must still complete.
                if (!await move(CancellationToken.None))
                {
                    // Another move was loading: this one never started, so the keys stay live.
                    _reverting = false;
                }
            }
            catch (Exception exception)
            {
                _reverting = false;
                _log.Exception(nameof(SessionCommands), exception);
            }
        }
    }
}
