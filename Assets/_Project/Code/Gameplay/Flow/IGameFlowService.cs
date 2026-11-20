using System.Threading;
using Cysharp.Threading.Tasks;

namespace Spatium.Gameplay.Flow
{
    /// <summary>
    /// Moves the app between its top-level states — <c>Boot → Entry → Assembly ⇄ Sandbox</c> (rules §4) — by loading each
    /// state's scene in single mode (the previous scene and its scope are torn down) after recording the request the new
    /// scene's scope reads. One move at a time: a request while a scene loads is ignored.
    /// </summary>
    public interface IGameFlowService
    {
        /// <summary>Boot → wherever the start-up options say (<c>-spatium-start entry|assembly|sandbox</c>, default the entry screen).</summary>
        UniTask EnterStartScreenAsync(CancellationToken cancellationToken);

        /// <summary>→ Entry: the entry screen.</summary>
        UniTask EnterEntryAsync(CancellationToken cancellationToken);

        /// <summary>→ Assembly: the hall opens with <paramref name="request"/>.</summary>
        UniTask EnterAssemblyAsync(AssemblyRequest request, CancellationToken cancellationToken);

        /// <summary>→ Sandbox: a session starts on the pad with <paramref name="request"/>'s vehicle.</summary>
        UniTask EnterSandboxAsync(SessionRequest request, CancellationToken cancellationToken);

        /// <summary>
        /// Sandbox → Sandbox (revert to launch): loads the sandbox scene afresh with the same request, replacing the running
        /// session — its scene and scope are torn down, and a new session starts from the pad.
        /// </summary>
        UniTask RestartSandboxAsync(CancellationToken cancellationToken);

        /// <summary>Sandbox → Assembly (revert to assembly): the hall opens with the current session's "as launched" design.</summary>
        UniTask RevertToAssemblyAsync(CancellationToken cancellationToken);
    }
}
