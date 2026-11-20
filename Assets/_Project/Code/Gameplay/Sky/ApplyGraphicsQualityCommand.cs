using System.Threading;
using Cysharp.Threading.Tasks;
using Spatium.Services.Commands;
using Spatium.Services.Rendering;

namespace Spatium.Gameplay.Sky
{
    /// <summary>Session start, after the sky is set up: applies the session's graphics quality tier (rules §13).</summary>
    public sealed class ApplyGraphicsQualityCommand : IAsyncCommand
    {
        readonly IGraphicsQualityService _quality;
        readonly GraphicsQualityTier _tier;

        public ApplyGraphicsQualityCommand(IGraphicsQualityService quality, GraphicsQualityTier tier)
        {
            _quality = quality;
            _tier = tier;
        }

        public UniTask ExecuteAsync(CancellationToken cancellationToken = default)
        {
            _quality.Apply(_tier);
            return UniTask.CompletedTask;
        }
    }
}
