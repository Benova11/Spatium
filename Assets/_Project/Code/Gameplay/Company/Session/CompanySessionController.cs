using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Spatium.Company.Session;
using Spatium.Company.State;
using Spatium.Gameplay.Company.Flow;
using Spatium.Gameplay.Flow;
using Spatium.Services.Commands;
using Spatium.Services.Diagnostics;
using Spatium.Services.Flow;
using VContainer.Unity;

namespace Spatium.Gameplay.Company.Session
{
    /// <summary>
    /// Startup step: the year. A save named by the request is taken up; otherwise — or when the save cannot be loaded — a new company is
    /// founded on the request's seed (a failed load founds one on the save's name, so the player is never left without a Board).
    /// </summary>
    public sealed class StartCompanyYearCommand : IAsyncCommand
    {
        readonly ICompanyRequestSource _request;
        readonly ICompanySession _session;
        readonly IYearRun _run;
        readonly ICompanyResume _resume;
        readonly ILogService _log;

        public StartCompanyYearCommand(ICompanyRequestSource request, ICompanySession session, IYearRun run, ICompanyResume resume, ILogService log)
        {
            _request = request ?? throw new ArgumentNullException(nameof(request));
            _session = session ?? throw new ArgumentNullException(nameof(session));
            _run = run ?? throw new ArgumentNullException(nameof(run));
            _resume = resume ?? throw new ArgumentNullException(nameof(resume));
            _log = log ?? throw new ArgumentNullException(nameof(log));
        }

        /// <summary>The seed of a company scene opened with no request (a scripted run that loads the scene by itself).</summary>
        const string UnrequestedSeed = "y1-unrequested";

        public async UniTask ExecuteAsync(CancellationToken cancellationToken = default)
        {
            CompanyRequest request = _request.CurrentCompany;
            if (request != null && request.Resumes)
            {
                if (await _resume.ResumeAsync(request.ResumeSlotId, cancellationToken))
                {
                    return;
                }

                _log.Warning(nameof(StartCompanyYearCommand), $"The company save '{request.ResumeSlotId}' could not be loaded; founding a new company.");
            }

            string seed = request == null ? UnrequestedSeed : request.Resumes ? request.ResumeSlotId : request.Seed;
            _session.Start(seed, new CompanyIdentity());
            _run.Begin(0);
        }
    }

    /// <summary>Startup step: enrol the company machine's states, hand it to the manager, put the Board up.</summary>
    public sealed class BuildCompanyFlowCommand : IAsyncCommand
    {
        readonly ICompanyFlowStateMachineSetup _setup;
        readonly ICompanyFlowStateMachine _machine;
        readonly IReadOnlyList<ICompanyFlowState> _states;
        readonly IStateMachineManager _manager;

        public BuildCompanyFlowCommand(ICompanyFlowStateMachineSetup setup, ICompanyFlowStateMachine machine, IReadOnlyList<ICompanyFlowState> states,
            IStateMachineManager manager)
        {
            _setup = setup ?? throw new ArgumentNullException(nameof(setup));
            _machine = machine ?? throw new ArgumentNullException(nameof(machine));
            _states = states ?? throw new ArgumentNullException(nameof(states));
            _manager = manager ?? throw new ArgumentNullException(nameof(manager));
        }

        public UniTask ExecuteAsync(CancellationToken cancellationToken = default)
        {
            for (int i = 0; i < _states.Count; i++)
            {
                _setup.Register(_states[i]);
            }

            _manager.Add(_setup);
            _machine.ChangeTo<BoardFlowState>();
            return UniTask.CompletedTask;
        }
    }

    /// <summary>
    /// Startup step (UX §1.2, S8 T6): a new company opens on the pad at dawn — its opening flight, booked by the scenario, is watched
    /// before the Board. A year taken up after that (its satellite is in the registry) stays on the Board.
    /// </summary>
    public sealed class OfferOpeningFlightCommand : IAsyncCommand
    {
        readonly Spatium.Gameplay.Company.Watch.IWatchDesk _watch;

        public OfferOpeningFlightCommand(Spatium.Gameplay.Company.Watch.IWatchDesk watch)
        {
            _watch = watch ?? throw new ArgumentNullException(nameof(watch));
        }

        public UniTask ExecuteAsync(CancellationToken cancellationToken = default)
        {
            _watch.OfferOpening();
            return UniTask.CompletedTask;
        }
    }

    /// <summary>The company scene's startup list, written out by its scope: the year, the screens, then the proofs it awaits.</summary>
    public interface ICompanyStartCommand : IAsyncCommand
    {
    }

    public sealed class CompanyStartCommand : ICompanyStartCommand
    {
        readonly IReadOnlyList<IAsyncCommand> _steps;

        public CompanyStartCommand(IReadOnlyList<IAsyncCommand> steps)
        {
            _steps = steps ?? throw new ArgumentNullException(nameof(steps));
        }

        public async UniTask ExecuteAsync(CancellationToken cancellationToken = default)
        {
            for (int i = 0; i < _steps.Count; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                await _steps[i].ExecuteAsync(cancellationToken);
            }
        }
    }

    /// <summary>Startup step: has the proofs the year awaits made (a new company's starting rocket; a loaded year's unfinished or stale ones).</summary>
    public sealed class RequestProofsCommand : IAsyncCommand
    {
        readonly IProofPump _proofs;

        public RequestProofsCommand(IProofPump proofs)
        {
            _proofs = proofs ?? throw new ArgumentNullException(nameof(proofs));
        }

        public UniTask ExecuteAsync(CancellationToken cancellationToken = default)
        {
            _proofs.Request();
            return UniTask.CompletedTask;
        }
    }

    /// <summary>Starts a company session and, with its scope, takes its machine of screens back out of the manager.</summary>
    public sealed class CompanySessionController : IAsyncStartable, IDisposable
    {
        readonly ICompanyStartCommand _start;
        readonly ICompanyFlowStateMachineSetup _machine;
        readonly IStateMachineManager _manager;
        readonly ILogService _log;

        public CompanySessionController(ICompanyStartCommand start, ICompanyFlowStateMachineSetup machine, IStateMachineManager manager, ILogService log)
        {
            _start = start ?? throw new ArgumentNullException(nameof(start));
            _machine = machine ?? throw new ArgumentNullException(nameof(machine));
            _manager = manager ?? throw new ArgumentNullException(nameof(manager));
            _log = log ?? throw new ArgumentNullException(nameof(log));
        }

        public async UniTask StartAsync(CancellationToken cancellation)
        {
            try
            {
                await _start.ExecuteAsync(cancellation);
                _log.Info(nameof(CompanySessionController), "Company session started.");
            }
            catch (OperationCanceledException)
            {
                // The scene was unloaded while starting. Not a failure.
            }
            catch (Exception exception)
            {
                _log.Exception(nameof(CompanySessionController), exception);
            }
        }

        public void Dispose() => _manager.Remove(_machine);
    }

    /// <summary>Leaving the company for the title screen: the year is saved first; the scene and its scope (the proofs under way) go with the load.</summary>
    public interface ICompanyExit
    {
        void ToMenu();

        /// <summary>The Record's "Start a new year one": a new company is founded in this one's place (the prototype has one save slot, and the new year takes it).</summary>
        void ToNewCompany();
    }

    public sealed class CompanyExit : ICompanyExit
    {
        readonly IGameFlowService _flow;
        readonly ICompanyAutosave _autosave;
        readonly ILogService _log;
        readonly IFlowRequests _requests;

        public CompanyExit(IGameFlowService flow, ICompanyAutosave autosave, ILogService log, IFlowRequests requests)
        {
            _requests = requests ?? throw new ArgumentNullException(nameof(requests));
            _flow = flow ?? throw new ArgumentNullException(nameof(flow));
            _autosave = autosave ?? throw new ArgumentNullException(nameof(autosave));
            _log = log ?? throw new ArgumentNullException(nameof(log));
        }

        // CancellationToken.None: loading a scene destroys this scope, and the load must still complete.
        public void ToMenu()
        {
            _autosave.Request();
            Leave(_flow.EnterEntryAsync(CancellationToken.None)).Forget();
        }

        public void ToNewCompany()
        {
            // Not saved first: the new company takes the one save slot, and a save of the old year still being written could land on it.
            Leave(_flow.EnterCompanyAsync(_requests.NewCompany(), CancellationToken.None)).Forget();
        }

        async UniTaskVoid Leave(UniTask<bool> move)
        {
            try
            {
                await move;
            }
            catch (Exception exception)
            {
                _log.Exception(nameof(CompanyExit), exception);
            }
        }
    }
}
