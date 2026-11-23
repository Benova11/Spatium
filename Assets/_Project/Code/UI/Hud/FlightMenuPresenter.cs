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
    /// offered when the flight was launched from the hall, after <c>Discard this flight since launch?</c> — and Exit to entry, all
    /// through <see cref="ISessionCommands"/>.
    /// </summary>
    public sealed class FlightMenuPresenter : IFlightMenu, IFramePresenter, IDisposable
    {
        enum Pending
        {
            None,
            RevertToAssembly,
            Exit,
        }

        readonly FlightMenuView _view;
        readonly ISessionInput _input;
        readonly ISessionCommands _session;
        readonly IWarpCommands _warp;
        readonly IFlightHudModel _hud;
        readonly Spatium.Gameplay.Map.IEscapeStep _escape;
        bool _bound, _pausedByMenu;
        Pending _pending;

        public FlightMenuPresenter(FlightMenuView view, ISessionInput input, ISessionCommands session, IWarpCommands warp, IFlightHudModel hud,
            Spatium.Gameplay.Map.IEscapeStep escape)
        {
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
                _view.RevertToLaunchClicked += _session.RevertToLaunch;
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
            _view.RevertToLaunchClicked -= _session.RevertToLaunch;
            _view.RevertToAssemblyClicked -= OnRevertToAssembly;
            _view.ExitClicked -= OnExit;
            _view.ConfirmClicked -= OnConfirm;
            _view.CancelClicked -= OnCancel;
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
        }

        void OnCancel()
        {
            _pending = Pending.None;
            _view.SetConfirm(null, null);
        }
    }
}
