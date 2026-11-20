using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Spatium.Services.Input
{
    /// <summary>
    /// The Input System adapter for all three control groups. Default bindings are the UX spec's table (§5),
    /// built in code; remapping will override them from saved settings. Keyboard and mouse only for now.
    /// </summary>
    public sealed class InputSystemControls : IFlightInput, ISessionInput, ICameraInput, IDisposable
    {
        readonly InputActionMap _map = new InputActionMap("Sandbox");

        readonly InputAction _pitch, _yaw, _roll, _throttle, _throttleFull, _throttleCut, _stage, _stability, _fine, _ascent;
        readonly InputAction[] _holds = new InputAction[9];
        readonly InputAction _warpUp, _warpDown, _warpReset, _map2, _pause, _hideHud, _frame, _cameraMode, _cameraReset;
        readonly InputAction _focusNext, _focusPrevious, _revert, _menu;
        readonly InputAction _orbitButton, _pointerDelta, _scroll, _fastZoom;

        public InputSystemControls()
        {
            _pitch = Axis("Pitch", "<Keyboard>/w", "<Keyboard>/s");
            _yaw = Axis("Yaw", "<Keyboard>/a", "<Keyboard>/d");
            _roll = Axis("Roll", "<Keyboard>/q", "<Keyboard>/e");
            _throttle = Axis("Throttle", "<Keyboard>/leftCtrl", "<Keyboard>/leftShift");
            _throttleFull = Button("ThrottleFull", "<Keyboard>/z");
            _throttleCut = Button("ThrottleCut", "<Keyboard>/x");
            _stage = Button("Stage", "<Keyboard>/space");
            _stability = Button("Stability", "<Keyboard>/t");
            _ascent = Button("AscentProgram", "<Keyboard>/g");
            _fine = Button("FineControl", "<Keyboard>/capsLock");

            for (int i = 0; i < _holds.Length; i++)
            {
                _holds[i] = _map.AddAction("Hold" + i, InputActionType.Button);
                _holds[i].AddCompositeBinding("OneModifier")
                    .With("Modifier", "<Keyboard>/alt")
                    .With("Binding", "<Keyboard>/" + i);
            }

            _warpUp = Button("WarpUp", "<Keyboard>/period");
            _warpDown = Button("WarpDown", "<Keyboard>/comma");
            _warpReset = Button("WarpReset", "<Keyboard>/slash");
            _map2 = Button("Map", "<Keyboard>/m");
            _pause = Button("Pause", "<Keyboard>/p");
            _hideHud = Button("HideHud", "<Keyboard>/f2");
            _frame = Button("Frame", "<Keyboard>/f");
            _cameraMode = Button("CameraMode", "<Keyboard>/v");
            _cameraReset = Button("CameraReset", "<Keyboard>/backspace");
            _focusNext = Button("FocusNext", "<Keyboard>/tab");
            // Not Shift+Tab: Left Shift is throttle up, and a key may do only one thing (UX spec §5).
            _focusPrevious = Button("FocusPrevious", "<Keyboard>/backquote");
            _revert = Button("RevertToLaunch", "<Keyboard>/f10");
            _menu = Button("Menu", "<Keyboard>/escape");

            _orbitButton = Button("Orbit", "<Mouse>/rightButton");
            _pointerDelta = _map.AddAction("PointerDelta", InputActionType.Value, "<Mouse>/delta");
            _scroll = _map.AddAction("Scroll", InputActionType.Value, "<Mouse>/scroll/y");
            // Alt (Option on macOS), not Shift: Shift is throttle up. Alt with the wheel never meets Alt with a digit (holds).
            _fastZoom = Button("FastZoom", "<Keyboard>/alt");

            _map.Enable();
        }

        FlightInputFrame IFlightInput.Read()
        {
            int hold = -1;
            for (int i = 0; i < _holds.Length; i++)
            {
                if (_holds[i].WasPressedThisFrame())
                {
                    hold = i;
                }
            }

            return new FlightInputFrame(
                _pitch.ReadValue<float>(), _yaw.ReadValue<float>(), _roll.ReadValue<float>(), _throttle.ReadValue<float>(),
                _throttleFull.WasPressedThisFrame(), _throttleCut.WasPressedThisFrame(), _stage.WasPressedThisFrame(),
                _stability.WasPressedThisFrame(), _fine.IsPressed(), hold, _ascent.WasPressedThisFrame());
        }

        SessionInputFrame ISessionInput.Read()
        {
            return new SessionInputFrame(
                _warpUp.WasPressedThisFrame(), _warpDown.WasPressedThisFrame(), _warpReset.WasPressedThisFrame(),
                _map2.WasPressedThisFrame(), _pause.WasPressedThisFrame(), _hideHud.WasPressedThisFrame(),
                _frame.WasPressedThisFrame(), _cameraMode.WasPressedThisFrame(), _cameraReset.WasPressedThisFrame(),
                _focusNext.WasPressedThisFrame(), _focusPrevious.WasPressedThisFrame(), _revert.WasPressedThisFrame(), _menu.WasPressedThisFrame());
        }

        CameraInputFrame ICameraInput.Read()
        {
            Vector2 delta = _orbitButton.IsPressed() ? _pointerDelta.ReadValue<Vector2>() : Vector2.zero;
            // One wheel notch reports ±120 on Windows and ±1-ish on macOS trackpads: normalise by sign and magnitude.
            float scroll = _scroll.ReadValue<float>();
            float notches = Mathf.Abs(scroll) > 10f ? scroll / 120f : scroll;
            return new CameraInputFrame(delta, notches, _fastZoom.IsPressed());
        }

        public void Dispose()
        {
            _map.Disable();
            _map.Dispose();
        }

        InputAction Axis(string name, string negative, string positive)
        {
            InputAction action = _map.AddAction(name, InputActionType.Value);
            action.AddCompositeBinding("1DAxis").With("Negative", negative).With("Positive", positive);
            return action;
        }

        InputAction Button(string name, string binding)
        {
            return _map.AddAction(name, InputActionType.Button, binding);
        }
    }
}
