using System.Threading;
using Cysharp.Threading.Tasks;
using Spatium.Services.Commands;
using Spatium.Services.Rendering;

namespace Spatium.Gameplay.Sky
{
    /// <summary>Session start, first step: sets up the sky adapter (its profile copy and the static lighting sky, ADR-0021).</summary>
    public sealed class InitializeSkyCommand : IAsyncCommand
    {
        readonly ISkyRendererSetup _sky;

        public InitializeSkyCommand(ISkyRendererSetup sky)
        {
            _sky = sky;
        }

        public UniTask ExecuteAsync(CancellationToken cancellationToken = default)
        {
            _sky.Initialize();
            return UniTask.CompletedTask;
        }
    }
}
