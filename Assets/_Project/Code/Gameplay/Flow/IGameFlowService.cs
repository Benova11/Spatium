using System.Threading;
using Cysharp.Threading.Tasks;

namespace Spatium.Gameplay.Flow
{
    /// <summary>Moves the app between its top-level states.</summary>
    public interface IGameFlowService
    {
        /// <summary>Boot → Sandbox: loads the sandbox scene, whose scope starts a session.</summary>
        UniTask EnterSandboxAsync(CancellationToken cancellationToken);

        /// <summary>
        /// Sandbox → Sandbox (revert to launch): loads the sandbox scene afresh, replacing the running one — its scene and
        /// scope are torn down, and a new session starts from the pad.
        /// </summary>
        UniTask RestartSandboxAsync(CancellationToken cancellationToken);
    }
}
