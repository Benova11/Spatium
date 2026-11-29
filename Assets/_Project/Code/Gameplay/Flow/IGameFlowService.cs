using System.Threading;
using Cysharp.Threading.Tasks;

namespace Spatium.Gameplay.Flow
{
    /// <summary>
    /// Moves the app between its top-level states — <c>Boot → Entry → Assembly ⇄ Sandbox</c> (the Test Range) and <c>Entry ⇄ Company</c> (rules §4) — by loading each
    /// state's scene in single mode (the previous scene and its scope are torn down) after recording the request the new
    /// scene's scope reads. One move at a time: a request while a scene loads is refused — its task completes at once with
    /// false, and the current request is left as it was. Each move completes with true once the new state is entered; a load
    /// that fails or is cancelled puts the previous request back and throws.
    /// </summary>
    public interface IGameFlowService
    {
        /// <summary>Boot → wherever the start-up options say (<c>-spatium-start entry|assembly|sandbox</c>, default the entry screen).</summary>
        UniTask<bool> EnterStartScreenAsync(CancellationToken cancellationToken);

        /// <summary>→ Entry: the entry screen.</summary>
        UniTask<bool> EnterEntryAsync(CancellationToken cancellationToken);

        /// <summary>→ Assembly: the hall opens with <paramref name="request"/>.</summary>
        UniTask<bool> EnterAssemblyAsync(AssemblyRequest request, CancellationToken cancellationToken);

        /// <summary>→ Sandbox: a session starts on the pad with <paramref name="request"/>'s vehicle.</summary>
        UniTask<bool> EnterSandboxAsync(SessionRequest request, CancellationToken cancellationToken);

        /// <summary>→ Company: the company scene opens on its Board with <paramref name="request"/> (a new company, or a save taken up).</summary>
        UniTask<bool> EnterCompanyAsync(CompanyRequest request, CancellationToken cancellationToken);

        /// <summary>
        /// Sandbox → Sandbox (revert to launch): loads the sandbox scene afresh with the same request, replacing the running
        /// session — its scene and scope are torn down, and a new session starts from the pad.
        /// </summary>
        UniTask<bool> RestartSandboxAsync(CancellationToken cancellationToken);

        /// <summary>Sandbox → Assembly (revert to assembly): the hall opens with the current session's "as launched" design.</summary>
        UniTask<bool> RevertToAssemblyAsync(CancellationToken cancellationToken);
    }
}
