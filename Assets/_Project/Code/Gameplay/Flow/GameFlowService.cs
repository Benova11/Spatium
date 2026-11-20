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

        public GameFlowService(IGameFlowStateMachine machine, IAssetService assets, GameFlowConfig config)
        {
            _machine = machine ?? throw new ArgumentNullException(nameof(machine));
            _assets = assets ?? throw new ArgumentNullException(nameof(assets));
            _config = config ?? throw new ArgumentNullException(nameof(config));
        }

        public async UniTask EnterSandboxAsync(CancellationToken cancellationToken)
        {
            await _assets.LoadSceneAsync(_config.SandboxSceneAddress, cancellationToken);
            _machine.ChangeTo<SandboxFlowState>();
        }
    }
}
