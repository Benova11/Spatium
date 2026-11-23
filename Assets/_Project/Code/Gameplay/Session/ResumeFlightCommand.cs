using System.Threading;
using Cysharp.Threading.Tasks;
using Spatium.Gameplay.Flow;
using Spatium.Services.Commands;

namespace Spatium.Gameplay.Session
{
    /// <summary>
    /// Loads a save into the session being started (S6 T6b; the save loader behind this Gameplay contract, wired in the composition root:
    /// Gameplay never references Meta). True when the flight now is the save's; false leaves the pad as it stood and the failure for the
    /// load screen to word (<see cref="LastFailed"/>).
    /// </summary>
    public interface IFlightResume
    {
        UniTask<bool> ResumeAsync(string slotId, CancellationToken cancellationToken);

        /// <summary>The save the last resume failed to load; empty when none failed.</summary>
        string LastFailed { get; }
    }

    /// <summary>
    /// Session start, after the vehicle stands on the pad and before the terrain wait (S6 T6b): a session from a save (CONTINUE, LOAD… on the
    /// entry screen) loads it here, before the first frame — so the first frame shows the saved flight, paused, with the ground under it loaded
    /// by the next step. A session on the pad does nothing.
    /// </summary>
    public sealed class ResumeFlightCommand : IAsyncCommand
    {
        readonly ISessionRequestSource _request;
        readonly IFlightResume _resume;

        public ResumeFlightCommand(ISessionRequestSource request, IFlightResume resume)
        {
            _request = request;
            _resume = resume;
        }

        public async UniTask ExecuteAsync(CancellationToken cancellationToken = default)
        {
            SessionRequest request = _request.CurrentSession;
            if (request != null && request.Resumes)
            {
                await _resume.ResumeAsync(request.ResumeSlotId, cancellationToken);
            }
        }
    }
}
