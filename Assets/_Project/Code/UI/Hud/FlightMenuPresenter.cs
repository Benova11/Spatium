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
    /// <summary>The flight menu's verbs and the pages it opens, as one dependency.</summary>
    public sealed class FlightMenuActions
    {
        public FlightMenuActions(ISessionCommands session, IRevertCommands reverts, IWarpCommands warp, Spatium.Gameplay.Map.IEscapeStep escape,
            IFlightSaver saver, IFlightLoader loader, MenuPages pages)
        {
            Loader = loader;
            Session = session;
            Reverts = reverts;
            Warp = warp;
            Escape = escape;
            Saver = saver;
            Pages = pages;
        }

        public ISessionCommands Session { get; }
        public IRevertCommands Reverts { get; }
        public IWarpCommands Warp { get; }
        public Spatium.Gameplay.Map.IEscapeStep Escape { get; }
        public IFlightSaver Saver { get; }

        /// <summary>The loader's count: any load closes the menu, leaving the flight paused (UX §11.2).</summary>
        public IFlightLoader Loader { get; }

        public MenuPages Pages { get; }
    }

    /// <summary>
    /// The flight menu (vehicle-assembly UX §12; living-vehicle UX §11.3, §12): <c>Esc</c> opens it and pauses the flight (spec §2.6: the sim
    /// pauses before the menu opens), <c>Esc</c> or Resume closes it and un-pauses if it paused — a page over it (the save or settings screen)
    /// takes <c>Esc</c> first, one layer a press. SAVE…, LOAD…, SETTINGS open the pages; Revert to launch (<c>F10</c>), Revert to assembly —
    /// offered when the flight was launched from the hall — Revert to checkpoint, each after its question (S5 T8, <see cref="IRevertCommands"/>),
    /// and Exit. Leaving the flight (exit, revert to assembly) autosaves it first (UX §11.3: <c>Leave this flight? It is saved; CONTINUE
    /// resumes it.</c>). After a load the menu closes and the flight stays paused (UX §11.2).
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
        }

        readonly FlightMenuView _view;
        readonly ISessionInput _input;
        readonly FlightMenuActions _actions;
        readonly IFlightHudModel _hud;
        readonly CancellationTokenSource _life = new CancellationTokenSource();
        bool _bound, _pausedByMenu, _leaving;
        int _loads;
        Pending _pending;

        public FlightMenuPresenter(FlightMenuView view, ISessionInput input, FlightMenuActions actions, IFlightHudModel hud)
        {
            _view = view;
            _input = input;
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

            if (_input.Read().Menu)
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

            _pending = Pending.None;
            _view.SetConfirm(null, null);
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
            _pending = Pending.RevertToLaunch;
            _view.SetConfirm(CheckpointText.LaunchPrompt, AssemblyText.RevertButton);
        }

        void OnRevertToCheckpoint()
        {
            if (!_actions.Reverts.TryGetCheckpoint(out Spatium.Core.Simulation.Checkpoint checkpoint))
            {
                return;
            }

            _pending = Pending.RevertToCheckpoint;
            _view.SetConfirm(CheckpointText.Prompt(checkpoint), AssemblyText.RevertButton);
        }

        void OnRevertToAssembly()
        {
            _pending = Pending.RevertToAssembly;
            _view.SetConfirm(AssemblyText.DiscardFlightPrompt, AssemblyText.RevertButton);
        }

        void OnExit()
        {
            _pending = Pending.Exit;
            _view.SetConfirm(SaveText.LeavePrompt, AssemblyText.ExitButton);
        }

        void OnConfirm()
        {
            Pending pending = _pending;
            _pending = Pending.None;
            _view.SetConfirm(null, null);
            if (pending == Pending.RevertToAssembly)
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

        /// <summary>Leaving the flight: the leaving autosave written first (CONTINUE resumes it), then the move — the flight menu stays meanwhile.</summary>
        async UniTaskVoid Leave(Action move)
        {
            if (_leaving)
            {
                return;
            }

            _leaving = true;
            try
            {
                if (_actions.Saver.CanSave == SaveRefusal.None)
                {
                    await _actions.Saver.AutosaveAsync(AutosaveMoment.LeavingFlight, _life.Token);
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

            move();
        }

        public void ExitFlight() => Leave(_actions.Session.ExitToEntry).Forget();

        void OnCancel()
        {
            _pending = Pending.None;
            _view.SetConfirm(null, null);
        }
    }
}
