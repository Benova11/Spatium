using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Spatium.Services.Assets;

namespace Spatium.Gameplay.Flow
{
    /// <inheritdoc cref="IGameFlowService"/>
    public sealed class GameFlowService : IGameFlowService
    {
        readonly IGameFlowStateMachine _machine;
        readonly IAssetService _assets;
        readonly GameFlowConfig _config;
        bool _loading;

        public GameFlowService(IGameFlowStateMachine machine, IAssetService assets, GameFlowConfig config)
        {
            _machine = machine ?? throw new ArgumentNullException(nameof(machine));
            _assets = assets ?? throw new ArgumentNullException(nameof(assets));
            _config = config ?? throw new ArgumentNullException(nameof(config));
        }

        public UniTask EnterSandboxAsync(CancellationToken cancellationToken) => LoadSandboxAsync(cancellationToken);

        public UniTask RestartSandboxAsync(CancellationToken cancellationToken) => LoadSandboxAsync(cancellationToken);

        /// <summary>
        /// Loads the sandbox scene in single mode: a running session's scene is unloaded and its scope disposed, then the
        /// new scene's scope starts a fresh session. One load at a time; a request during a load is ignored.
        /// </summary>
        async UniTask LoadSandboxAsync(CancellationToken cancellationToken)
        {
            if (_loading)
            {
                return;
            }

            _loading = true;
            try
            {
                await _assets.LoadSceneAsync(_config.SandboxSceneAddress, cancellationToken);
                _machine.ChangeTo<SandboxFlowState>();
            }
            finally
            {
                _loading = false;
            }
        }
    }
}
