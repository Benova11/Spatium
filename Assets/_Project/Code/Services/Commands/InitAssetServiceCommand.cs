using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Spatium.Services.Assets;

namespace Spatium.Services.Commands
{
    /// <summary>Boot step: bring Addressables up before anything asks it for content.</summary>
    public sealed class InitAssetServiceCommand : IAsyncCommand
    {
        readonly IAssetServiceInitializer _assets;

        public InitAssetServiceCommand(IAssetServiceInitializer assets)
        {
            _assets = assets ?? throw new ArgumentNullException(nameof(assets));
        }

        public UniTask ExecuteAsync(CancellationToken cancellationToken = default)
            => _assets.InitializeAsync(cancellationToken);
    }
}
