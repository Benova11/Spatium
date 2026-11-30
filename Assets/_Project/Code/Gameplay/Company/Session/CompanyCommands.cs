using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Spatium.Company.Commands;
using Spatium.Company.Session;
using Spatium.Services.Diagnostics;

namespace Spatium.Gameplay.Company.Session
{
    /// <summary>
    /// Has the awaited proofs made, without waiting for them: called after a new company, a load, an undo and any accepted decision (a
    /// sheet may have been committed). A run under way takes up what was added; the service's scope ends it.
    /// </summary>
    public interface IProofPump
    {
        void Request();
    }

    public sealed class ProofPump : IProofPump
    {
        readonly IProofService _proofs;
        readonly ILogService _log;

        public ProofPump(IProofService proofs, ILogService log)
        {
            _proofs = proofs ?? throw new ArgumentNullException(nameof(proofs));
            _log = log ?? throw new ArgumentNullException(nameof(log));
        }

        public void Request() => Run().Forget();

        async UniTaskVoid Run()
        {
            try
            {
                await _proofs.ProvePending(CancellationToken.None);
            }
            catch (OperationCanceledException)
            {
                // The scene is going, or the run this one joined was cancelled: the records stay provisional and the next request takes them up.
            }
            catch (Exception exception)
            {
                _log.Exception(nameof(ProofPump), exception);
            }
        }
    }

    /// <summary>
    /// The screens' one way to change the company (they never hold the session): a decision applied, then the proofs it may have asked
    /// for requested and the year saved. A refusal comes back with its reasons and changes nothing.
    /// </summary>
    public interface ICompanyCommands
    {
        CommandResult Do(ICompanyCommand command);

        /// <summary>Takes back the player's last decision; false when there is none.</summary>
        bool Undo();

        /// <summary>Enter: past the halt on screen, or time to the next stop (<see cref="IYearRun.Run"/>).</summary>
        RunResult Run();
    }

    /// <summary>
    /// Time a step at a time, for a run that is shown as it goes (<see cref="IYearRun.Step"/>): past the halt on screen, or one month
    /// ended. The Board's time run is its one caller.
    /// </summary>
    public interface ICompanyTimeStep
    {
        RunResult Step();
    }

    public sealed class CompanyCommands : ICompanyCommands, ICompanyTimeStep
    {
        readonly ICompanySession _session;
        readonly IYearRun _run;
        readonly IProofPump _proofs;
        readonly ICompanyAutosave _autosave;

        public CompanyCommands(ICompanySession session, IYearRun run, IProofPump proofs, ICompanyAutosave autosave)
        {
            _session = session ?? throw new ArgumentNullException(nameof(session));
            _run = run ?? throw new ArgumentNullException(nameof(run));
            _proofs = proofs ?? throw new ArgumentNullException(nameof(proofs));
            _autosave = autosave ?? throw new ArgumentNullException(nameof(autosave));
        }

        public CommandResult Do(ICompanyCommand command)
        {
            CommandResult result = _session.Apply(command);
            if (result.Accepted)
            {
                _proofs.Request();
                _autosave.Request();
            }

            return result;
        }

        public bool Undo()
        {
            bool undone = _session.Undo();
            if (undone)
            {
                _proofs.Request();
                _autosave.Request();
            }

            return undone;
        }

        public RunResult Run() => After(_run.Run());

        public RunResult Step() => After(_run.Step());

        RunResult After(RunResult result)
        {
            if (result.Moved)
            {
                _proofs.Request();
                _autosave.Request();
            }

            return result;
        }
    }

    /// <summary>
    /// Keeps the company year on disk (the prototype's one company save: written at every decision and stop, so it loads at any stop).
    /// Implemented in the composition root over Meta's company saves; Gameplay only asks.
    /// </summary>
    public interface ICompanyAutosave
    {
        /// <summary>Saves the year as it stands now, without waiting for the disk; requests while one is written are folded into one more.</summary>
        void Request();
    }

    /// <summary>Takes a saved company year up (the composition root's adapter on Meta's loader). False when the save could not be loaded: nothing changed.</summary>
    public interface ICompanyResume
    {
        UniTask<bool> ResumeAsync(string slotId, CancellationToken cancellation);
    }
}
