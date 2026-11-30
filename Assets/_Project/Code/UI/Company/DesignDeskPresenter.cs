using System;
using Spatium.Company.Commands;
using Spatium.Gameplay.Company.Desk;
using Spatium.Gameplay.Company.Flow;
using Spatium.Services.Input;
using VContainer.Unity;

namespace Spatium.UI.Company
{
    /// <summary>The desk's buttons for scripted runs (captures, tests): what its sheet, its cards and its keys do.</summary>
    public interface IDesignDeskCommands
    {
        void ChooseEngine(int stage, string engineId);

        void StepEngines(int stage, int by);

        void StepTank(int stage, int by);

        void ChooseProposal(int index);

        void ChooseJob(string jobId);

        /// <summary>The primary action (Enter): Prove — or, while a proof flies, nothing (stopping it is <see cref="StopProving"/>).</summary>
        void Prove();

        void StopProving();

        void Build();

        void Discard();

        void Back();
    }

    /// <summary>Where the desk's presenter gets its screen and keys, and how it leaves: one dependency.</summary>
    public sealed class DeskScreen
    {
        public DeskScreen(ICompanyScreenReader screens, ICompanyFlow flow, ICompanyInput input)
        {
            Screens = screens ?? throw new ArgumentNullException(nameof(screens));
            Flow = flow ?? throw new ArgumentNullException(nameof(flow));
            Input = input ?? throw new ArgumentNullException(nameof(input));
        }

        public ICompanyScreenReader Screens { get; }
        public ICompanyFlow Flow { get; }
        public ICompanyInput Input { get; }
    }

    /// <summary>
    /// Runs the design desk (year-one UX §4; S8 T5): brings it up with its screen, turns the sheet's steppers, the proposals' cards, the
    /// buttons and the keys into the desk's changes (<see cref="IDesignDesk"/>) and the company's commands, and has the panels filled
    /// (<see cref="IDeskPanels"/>) when the desk's version moves — never every frame; a rehearsal landing fills the proof panel alone. Up only while the Design screen is; unsubscribes
    /// with the scope.
    /// </summary>
    public sealed class DesignDeskPresenter : ITickable, IDisposable, IDesignDeskCommands
    {
        readonly IDesignDeskView _view;
        readonly IDesignDesk _desk;
        readonly IDeskPanels _panels;
        readonly DeskScreen _screen;
        bool _bound, _up;
        int _shown = -1, _proofShown = -1;
        string _message = string.Empty;
        DeskTone _messageTone;

        public DesignDeskPresenter(IDesignDeskView view, IDesignDesk desk, IDeskPanels panels, DeskScreen screen)
        {
            _view = view ?? throw new ArgumentNullException(nameof(view));
            _desk = desk ?? throw new ArgumentNullException(nameof(desk));
            _panels = panels ?? throw new ArgumentNullException(nameof(panels));
            _screen = screen ?? throw new ArgumentNullException(nameof(screen));
        }

        public void Tick()
        {
            if (!_bound && !Bind())
            {
                return;
            }

            if (!_screen.Screens.Ready)
            {
                return;
            }

            CompanyInputFrame keys = _screen.Input.Read();
            bool up = _screen.Screens.Screen == CompanyScreen.Design;
            if (up != _up)
            {
                // The frame the screen comes up its key is the Board's (D): the desk's keys count from the next.
                _up = up;
                _view.SetVisible(up);
                if (up)
                {
                    Say(string.Empty, DeskTone.Plain);
                    _desk.Show();
                    _shown = -1;
                }
            }
            else if (up)
            {
                Keys(keys);
            }

            if (!_up)
            {
                return;
            }

            _desk.Tick();
            if (_desk.Version != _shown)
            {
                _shown = _desk.Version;
                _proofShown = _desk.ProofVersion;
                _panels.Fill(_view, _message, _messageTone);
            }
            else if (_desk.ProofVersion != _proofShown)
            {
                // A rehearsal landed: its list, and nothing else (gate-4 A-S6: not the whole desk sixty times a proof).
                _proofShown = _desk.ProofVersion;
                _panels.FillProof(_view);
            }
        }

        bool Bind()
        {
            if (!_view.TryBind())
            {
                return false;
            }

            _bound = true;
            _view.SetVisible(false);
            _view.SetLabels(DeskText.Engine, DeskText.Engines, DeskText.TankLength, DeskText.Recovery, DeskText.ThrowAway, DeskText.BringBackLater, DeskText.NoseCover,
                DeskText.CostAFlight, DeskText.EngineLines);
            _view.EngineChosen += ChooseEngine;
            _view.EnginesStepped += StepEngines;
            _view.TankStepped += StepTank;
            _view.NoseChosen += OnNose;
            _view.QualifyClicked += OnQualify;
            _view.JobChosen += ChooseJob;
            _view.ProposalChosen += ChooseProposal;
            _view.ProveClicked += OnPrimary;
            _view.BuildClicked += Build;
            _view.DiscardClicked += Discard;
            _view.BackClicked += Back;
            return true;
        }

        public void Dispose()
        {
            if (!_bound)
            {
                return;
            }

            _view.EngineChosen -= ChooseEngine;
            _view.EnginesStepped -= StepEngines;
            _view.TankStepped -= StepTank;
            _view.NoseChosen -= OnNose;
            _view.QualifyClicked -= OnQualify;
            _view.JobChosen -= ChooseJob;
            _view.ProposalChosen -= ChooseProposal;
            _view.ProveClicked -= OnPrimary;
            _view.BuildClicked -= Build;
            _view.DiscardClicked -= Discard;
            _view.BackClicked -= Back;
        }

        void Keys(CompanyInputFrame keys)
        {
            bool proving = _desk.Proving.Status == DeskProofStatus.Running;
            if (keys.Run) Prove();
            if (keys.Back)
            {
                // Esc is back a layer (UX §1.1): out of a proof that flies first, then out of the desk.
                if (proving) StopProving();
                else Back();
            }

            if (keys.Board) Back();
            if (keys.Record) _screen.Flow.Go(CompanyScreen.Record);
        }

        // ---- The player's intents ------------------------------------------------------------------------------------------------------

        public void ChooseEngine(int stage, string engineId)
        {
            Say(string.Empty, DeskTone.Plain);
            _desk.SetEngine(stage, engineId);
        }

        public void StepEngines(int stage, int by)
        {
            Say(string.Empty, DeskTone.Plain);
            _desk.StepEngines(stage, by);
        }

        public void StepTank(int stage, int by)
        {
            Say(string.Empty, DeskTone.Plain);
            _desk.StepTank(stage, by);
        }

        void OnNose(string fairingId)
        {
            Say(string.Empty, DeskTone.Plain);
            _desk.SetFairing(fairingId);
        }

        public void ChooseProposal(int index)
        {
            Say(string.Empty, DeskTone.Plain);
            _desk.Apply(index);
        }

        public void ChooseJob(string jobId) => _desk.SetTarget(jobId);

        void OnQualify(string engineId)
        {
            CommandResult result = _desk.Qualify(engineId);
            Say(result.Accepted ? string.Empty : string.Join(" ", result.Reasons), DeskTone.Caution);
        }

        void OnPrimary()
        {
            if (_desk.Proving.Status == DeskProofStatus.Running)
            {
                StopProving();
            }
            else
            {
                Prove();
            }
        }

        public void Prove()
        {
            if (!_panels.CanProve)
            {
                return;
            }

            Say(string.Empty, DeskTone.Plain);
            _desk.Prove();
        }

        public void StopProving()
        {
            if (_desk.Proving.Status != DeskProofStatus.Running)
            {
                return;
            }

            _desk.CancelProof();
            Say(DeskText.ProofCancelled, DeskTone.Caution);
        }

        public void Build()
        {
            if (!_panels.CanBuild)
            {
                return;
            }

            CommandResult result = _desk.Commit();
            if (!result.Accepted)
            {
                Say(string.Join(" ", result.Reasons), DeskTone.Caution);
                return;
            }

            // Built: the Board has the news (the order, the refit, the first flights that wait for their go).
            Say(DeskText.Ordered(_desk.DesignName, _desk.Block), DeskTone.Good);
            _screen.Flow.Go(CompanyScreen.Board);
        }

        public void Discard()
        {
            Say(string.Empty, DeskTone.Plain);
            _desk.Discard();
        }

        public void Back() => _screen.Flow.Go(CompanyScreen.Board);

        /// <summary>The line under the sheet: why the last action was refused, or what it did. Shown at the next frame.</summary>
        void Say(string message, DeskTone tone)
        {
            if (message == _message && tone == _messageTone)
            {
                return;
            }

            _message = message;
            _messageTone = tone;
            _shown = -1;
        }
    }
}
