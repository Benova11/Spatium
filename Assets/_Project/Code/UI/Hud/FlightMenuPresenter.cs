using System;
using Spatium.Gameplay.Hud;
using Spatium.Gameplay.Session;
using Spatium.Services.Input;
using Spatium.UI.Assembly;

namespace Spatium.UI.Hud
{
    /// <summary>
    /// The flight menu (vehicle-assembly UX §12): <c>Esc</c> opens it and pauses the flight (spec §2.6: the sim pauses before the
    /// menu opens), <c>Esc</c> or Resume closes it and un-pauses if it paused. Revert to launch (<c>F10</c>), Revert to assembly —
    /// offered when the flight was launched from the hall, after <c>Discard this flight since launch?</c> — Revert to checkpoint and to launch,
    /// each after its question (S5 T8, <see cref="IRevertCommands"/>), and Exit to entry, all through the session's commands.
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
        readonly ISessionCommands _session;
        readonly IRevertCommands _reverts;
        readonly IWarpCommands _warp;
        readonly IFlightHudModel _hud;
        readonly Spatium.Gameplay.Map.IEscapeStep _escape;
        bool _bound, _pausedByMenu;
        Pending _pending;

        public FlightMenuPresenter(FlightMenuView view, ISessionInput input, ISessionCommands session, IRevertCommands reverts, IWarpCommands warp,
            IFlightHudModel hud, Spatium.Gameplay.Map.IEscapeStep escape)
        {
            _reverts = reverts;
            _escape = escape;
            _view = view;
            _input = input;
            _session = session;
            _warp = warp;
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
                _view.ConfirmClicked += OnConfirm;
                _view.CancelClicked += OnCancel;
                _view.SetOpen(false);
            }

            if (_input.Read().Menu)
            {
                if (IsOpen)
                {
                    Close();
                }
                else if (!_escape.TryStepBack())
                {
                    // Esc steps back a layer at a time (planning UX §9): a map selection first, then the menu.
                    Open();
                }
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
                _warp.TogglePause();
            }

            _pending = Pending.None;
            _view.SetConfirm(null, null);
            _view.SetRevertToAssemblyOffered(_session.CameFromAssembly);
            _view.SetOpen(true);
        }

        public void Close()
        {
            if (!IsOpen)
            {
                return;
            }

            IsOpen = false;
            _view.SetOpen(false);
            if (_pausedByMenu && _hud.Paused)
            {
                _warp.TogglePause();
            }

            _pausedByMenu = false;
        }

        public void Dispose()
        {
            if (!_bound)
            {
                return;
            }

            _view.ResumeClicked -= Close;
            _view.RevertToLaunchClicked -= OnRevertToLaunch;
            _view.RevertToCheckpointClicked -= OnRevertToCheckpoint;
            _view.RevertToAssemblyClicked -= OnRevertToAssembly;
            _view.ExitClicked -= OnExit;
            _view.ConfirmClicked -= OnConfirm;
            _view.CancelClicked -= OnCancel;
        }

        /// <summary>UX return-and-entry §12.1 (S5 T8): a revert discards the flight since — the menu asks first, as for the other ways out.</summary>
        void OnRevertToLaunch()
        {
            _pending = Pending.RevertToLaunch;
            _view.SetConfirm(CheckpointText.LaunchPrompt, AssemblyText.RevertButton);
        }

        void OnRevertToCheckpoint()
        {
            if (!_reverts.TryGetCheckpoint(out Spatium.Core.Simulation.Checkpoint checkpoint))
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
            _view.SetConfirm(AssemblyText.LeaveFlightPrompt, AssemblyText.ExitButton);
        }

        void OnConfirm()
        {
            Pending pending = _pending;
            _pending = Pending.None;
            _view.SetConfirm(null, null);
            if (pending == Pending.RevertToAssembly)
            {
                _session.RevertToAssembly();
            }
            else if (pending == Pending.Exit)
            {
                _session.ExitToEntry();
            }
            else if (pending == Pending.RevertToLaunch)
            {
                _reverts.RevertToLaunch();
            }
            else if (pending == Pending.RevertToCheckpoint && _reverts.RevertToCheckpoint())
            {
                Close();
            }
        }

        void OnCancel()
        {
            _pending = Pending.None;
            _view.SetConfirm(null, null);
        }
    }
}
