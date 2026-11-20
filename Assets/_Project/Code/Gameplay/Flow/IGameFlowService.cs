using System.Threading;
using Cysharp.Threading.Tasks;

namespace Spatium.Gameplay.Flow
{
    /// <summary>Moves the app between its top-level states.</summary>
    public interface IGameFlowService
    {
        UniTask EnterSandboxAsync(CancellationToken cancellationToken);
    }
}
