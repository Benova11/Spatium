using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Spatium.Gameplay.Hud;
using Spatium.Gameplay.Session;
using Spatium.Meta.Saves;
using Spatium.Services.Input;
using Spatium.UI.Assembly;
using Spatium.UI.Saves;

namespace Spatium.UI.Hud
{
    /// <summary>The flight menu's verbs, the saves it reads and the pages it opens, as one dependency.</summary>
    public sealed class FlightMenuActions
    {
        public FlightMenuActions(ISessionCommands session, IRevertCommands reverts, IWarpCommands warp, Spatium.Gameplay.Map.IEscapeStep escape,
            SaveServices saves, SaveEntryWords saveWords, MenuPages pages)
        {
            Saves = saves;
            SaveWords = saveWords;
            Session = session;
            Reverts = reverts;
            Warp = warp;
            Escape = escape;
            Pages = pages;
        }

        public ISessionCommands Session { get; }
        public IRevertCommands Reverts { get; }
        public IWarpCommands Warp { get; }
        public Spatium.Gameplay.Map.IEscapeStep Escape { get; }
        public SaveServices Saves { get; }

        /// <summary>A save's name and MET in the save screen's words (the failed leave's "the last save is …").</summary>
        public SaveEntryWords SaveWords { get; }

        public IFlightSaver Saver => Saves.Saver;

        /// <summary>The loader's count: any load closes the menu, leaving the flight paused (UX §11.2).</summary>
        public IFlightLoader Loader => Saves.Loader;

        public MenuPages Pages { get; }
    }

    /// <summary>
    /// The flight menu (vehicle-assembly UX §12; living-vehicle UX §11.3, §12): <c>Esc</c> opens it and pauses the flight (spec §2.6: the sim
    /// pauses before the menu opens), <c>Esc</c> or Resume closes it and un-pauses if it paused — a page over it (the save or settings screen)
    /// takes <c>Esc</c> first, one layer a press. SAVE…, LOAD…, SETTINGS open the pages; Revert to launch (<c>F10</c>), Revert to assembly —
    /// offered when the flight was launched from the hall — Revert to checkpoint, each after its question (S5 T8, <see cref="IRevertCommands"/>),
    /// and Exit. Leaving the flight (exit, revert to assembly) autosaves it first (UX §11.3: <c>Leave this flight? It is saved; CONTINUE
    /// resumes it.</c> — worded from <see cref="IFlightSaver.CanSave"/>, so it never promises a save that cannot happen); the move waits for
    /// the write, and a write that fails asks again with its reason and the last save (<c>LEAVE WITHOUT SAVING</c> / <c>STAY</c>; STAY is the
    /// default: <c>Enter</c> and <c>Esc</c> both answer STAY, only the click leaves). After a load the menu closes and the flight stays paused (UX §11.2).
    /// </summary>
    public sealed class FlightMenuPresenter : IFlightMenu, IFramePresenter, IDisposable
    {
        enum Pending
        {
            None,
            RevertToAssembly,
            Exit,
            RevertToLaunch,
            RevertToCheckpoint,
            LeaveUnsaved,
        }

        readonly FlightMenuView _view;
        readonly ISessionInput _input;
        readonly IMenuInput _keys;
        readonly FlightMenuActions _actions;
        readonly IFlightHudModel _hud;
        readonly CancellationTokenSource _life = new CancellationTokenSource();
        bool _bound, _pausedByMenu, _leaving, _leaveArmed;
        int _loads;
        Pending _pending;
        Action _unsavedMove;

        public FlightMenuPresenter(FlightMenuView view, ISessionInput input, IMenuInput keys, FlightMenuActions actions, IFlightHudModel hud)
        {
            _view = view;
            _input = input;
            _keys = keys;
            _actions = actions;
            _hud = hud;
        }

        public bool IsOpen { get; private set; }

        public void Present(float frameSeconds)
        {
            if (!_bound)
            {
                if (!_view.TryBind())
                {
                    return;
                }

                _bound = true;
                _view.ResumeClicked += Close;
                _view.RevertToLaunchClicked += OnRevertToLaunch;
                _view.RevertToCheckpointClicked += OnRevertToCheckpoint;
                _view.RevertToAssemblyClicked += OnRevertToAssembly;
                _view.ExitClicked += OnExit;
                _view.SaveClicked += OnSave;
                _view.LoadClicked += OnLoad;
                _view.SettingsClicked += OnSettings;
                _view.ConfirmClicked += OnConfirm;
                _view.CancelClicked += OnCancel;
                _view.SetOpen(false);
            }

            if (_actions.Loader.LoadCount != _loads)
            {
                // A load (F9, the load screen, a revert): back to the flight, paused — the load arrives paused (UX §11.2).
                _loads = _actions.Loader.LoadCount;
                CloseLeavingPaused();
            }

            bool menuKey = _input.Read().Menu;
            if (_pending == Pending.LeaveUnsaved && IsOpen && !_actions.Pages.IsOpen)
            {
                // The failed leave's default is STAY (UX gate re-run, S6): Enter and Esc both answer it; leaving takes the click. Only a key
                // pressed after the question was shown answers it (T19 N4): the press on the frame that asked it is ignored.
                if (menuKey || _keys.Read().Confirm)
                {
                    if (_leaveArmed)
                    {
                        OnCancel();
                    }

                    menuKey = false;
                }
                else
                {
                    _leaveArmed = true;
                }
            }

            if (menuKey)
            {
                if (_actions.Pages.TryStepBack())
                {
                    // A page over the menu took this Esc.
                }
                else if (IsOpen)
                {
                    Close();
                }
                else if (!_actions.Escape.TryStepBack())
                {
                    // Esc steps back a layer at a time (planning UX §9): a map selection first, then the menu.
                    Open();
                }
            }

            if (IsOpen)
            {
                _view.SetCovered(_actions.Pages.IsOpen);
            }
        }

        public void Open()
        {
            if (IsOpen || !_bound)
            {
                return;
            }

            IsOpen = true;
            _pausedByMenu = !_hud.Paused;
            if (_pausedByMenu)
            {
                _actions.Warp.TogglePause();
            }

            Ask(Pending.None, null, null);
            _view.SetRevertToAssemblyOffered(_actions.Session.CameFromAssembly);
            _view.SetCovered(false);
            _view.SetOpen(true);
        }

        public void Close()
        {
            bool resume = IsOpen && _pausedByMenu;
            CloseLeavingPaused();
            if (resume && _hud.Paused)
            {
                _actions.Warp.TogglePause();
            }
        }

        public void CloseLeavingPaused()
        {
            while (_actions.Pages.TryStepBack())
            {
            }

            if (!IsOpen)
            {
                return;
            }

            IsOpen = false;
            _view.SetOpen(false);
            _pausedByMenu = false;
        }

        public void Dispose()
        {
            _life.Cancel();
            _life.Dispose();
            if (!_bound)
            {
                return;
            }

            _view.ResumeClicked -= Close;
            _view.RevertToLaunchClicked -= OnRevertToLaunch;
            _view.RevertToCheckpointClicked -= OnRevertToCheckpoint;
            _view.RevertToAssemblyClicked -= OnRevertToAssembly;
            _view.ExitClicked -= OnExit;
            _view.SaveClicked -= OnSave;
            _view.LoadClicked -= OnLoad;
            _view.SettingsClicked -= OnSettings;
            _view.ConfirmClicked -= OnConfirm;
            _view.CancelClicked -= OnCancel;
        }

        void OnSave() => _actions.Pages.Saves.Open(SaveScreenMode.Save);

        void OnLoad() => _actions.Pages.Saves.Open(SaveScreenMode.Load);

        void OnSettings() => _actions.Pages.Settings.Open();

        /// <summary>UX return-and-entry §12.1 (S5 T8): a revert discards the flight since — the menu asks first, as for the other ways out.</summary>
        void OnRevertToLaunch()
        {
            Ask(Pending.RevertToLaunch, CheckpointText.LaunchPrompt, AssemblyText.RevertButton);
        }

        void OnRevertToCheckpoint()
        {
            if (!_actions.Reverts.TryGetCheckpoint(out Spatium.Core.Simulation.Checkpoint checkpoint))
            {
                return;
            }

            Ask(Pending.RevertToCheckpoint, CheckpointText.Prompt(checkpoint), AssemblyText.RevertButton);
        }

        void OnRevertToAssembly()
        {
            Ask(Pending.RevertToAssembly, AssemblyText.DiscardFlightPrompt, AssemblyText.RevertButton);
        }

        void OnExit()
        {
            Ask(Pending.Exit, SaveText.LeavePrompt(_actions.Saver.CanSave), AssemblyText.ExitButton);
        }

        void OnConfirm()
        {
            Pending pending = _pending;
            Action unsaved = _unsavedMove;
            Ask(Pending.None, null, null);
            if (pending == Pending.LeaveUnsaved)
            {
                // The leaving autosave failed and the player leaves all the same.
                unsaved?.Invoke();
            }
            else if (pending == Pending.RevertToAssembly)
            {
                Leave(_actions.Session.RevertToAssembly).Forget();
            }
            else if (pending == Pending.Exit)
            {
                ExitFlight();
            }
            else if (pending == Pending.RevertToLaunch)
            {
                _actions.Reverts.RevertToLaunch();
            }
            else if (pending == Pending.RevertToCheckpoint)
            {
                _actions.Reverts.RevertToCheckpoint();
            }
        }

        /// <summary>
        /// Leaving the flight: the leaving autosave written first (CONTINUE resumes it), then the move — the flight menu stays meanwhile. A flight
        /// that cannot be saved now leaves unsaved (its question said so); a write that fails stops here and asks, with the reason.
        /// </summary>
        async UniTaskVoid Leave(Action move)
        {
            if (_leaving)
            {
                return;
            }

            _leaving = true;
            FlightSaveResult result = null;
            try
            {
                if (_actions.Saver.CanSave == SaveRefusal.None)
                {
                    result = await _actions.Saver.AutosaveAsync(AutosaveMoment.LeavingFlight, _life.Token);
                }
            }
            catch (OperationCanceledException)
            {
                return;
            }
            finally
            {
                _leaving = false;
            }

            if (result != null && !result.Succeeded)
            {
                Open();
                Ask(Pending.LeaveUnsaved, LeaveUnsavedQuestion(result.Refusal), SaveText.LeaveWithoutSavingButton, SaveText.StayButton);
                _unsavedMove = move;
                return;
            }

            move();
        }

        public void ExitFlight() => Leave(_actions.Session.ExitToEntry).Forget();

        /// <summary>The failed leave's question: the refusal's cause and, when this flight has a save on disk, the newest one to come back to.</summary>
        string LeaveUnsavedQuestion(SaveRefusal refusal)
        {
            SaveServices saves = _actions.Saves;
            return saves.Catalogue.TryGetNewestLoadable(saves.Flight.FlightId, out SaveEntry last)
                ? SaveText.LeaveUnsavedPrompt(refusal, _actions.SaveWords.Name(last), _actions.SaveWords.Met(last))
                : SaveText.LeaveUnsavedPrompt(refusal, string.Empty, string.Empty);
        }

        /// <summary>The confirm line: what confirming does, its question and its buttons' words; <see cref="Pending.None"/> hides it.</summary>
        void Ask(Pending pending, string question, string confirmWord, string cancelWord = AssemblyText.CancelButton)
        {
            _pending = pending;
            _leaveArmed = false;
            _unsavedMove = null;
            _view.SetConfirm(question, confirmWord, cancelWord);
        }

        void OnCancel() => Ask(Pending.None, null, null);
    }
}
