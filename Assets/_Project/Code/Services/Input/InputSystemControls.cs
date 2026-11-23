using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Spatium.Services.Input
{
    /// <summary>
    /// The Input System adapter for the sandbox's control groups: flight, session, camera, the map's planning keys and the
    /// pointer. Default bindings are the UX specs' tables (HUD §5, planning §9), built in code; remapping will override them
    /// from saved settings. Keyboard and mouse only for now. The map is disabled and disposed with the session's scope.
    /// </summary>
    public sealed class InputSystemControls : IFlightInput, ISessionInput, ICameraInput, IPlanningInput, IPointerInput, IKeyReferenceSource, IDisposable
    {
        readonly InputActionMap _map = new InputActionMap("Sandbox");

        readonly InputAction _pitch, _yaw, _roll, _throttle, _throttleFull, _throttleCut, _stage, _stability, _fine, _ascent, _programSelect, _gear, _hint, _chutes, _antenna, _systems;
        readonly InputAction[] _holds = new InputAction[9];
        readonly InputAction _warpUp, _warpDown, _warpReset, _map2, _pause, _hideHud, _frame, _cameraMode, _cameraReset;
        readonly InputAction _focusNext, _focusPrevious, _revert, _menu, _panelLighting, _confirm, _quicksave, _quickload;
        readonly InputAction _orbitButton, _pointerDelta, _scroll, _fastZoom;
        readonly InputAction _addNode, _target, _deleteNode, _earlier, _later, _orbitEarlier, _orbitLater, _warpToEvent, _grid, _frameMap;
        readonly InputAction[] _nudges = new InputAction[6];
        readonly InputAction _pointerPosition, _primary, _doubleClick;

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
            // Planning UX §9: C steps the program selection, U deploys / stows the legs, F1 the hint line.
            _programSelect = Button("ProgramSelect", "<Keyboard>/c");
            _gear = Button("LandingGear", "<Keyboard>/u");
            _hint = Button("Hint", "<Keyboard>/f1");
            // UX return-and-entry §13: O deploys the next parachute set, Alt+O arms / disarms (read with Alt below).
            _chutes = Button("Parachutes", "<Keyboard>/o");
            // UX living-vehicle §4: Alt+U the solar wings (U alone the legs), Alt+H the high-gain antenna (H stays reserved), Alt+B the
            // dead-band (B alone adds a node on the map), F6 the SYSTEMS block. Read with Alt below.
            _antenna = Button("HighGainAntenna", "<Keyboard>/h");
            _systems = Button("SystemsBlock", "<Keyboard>/f6");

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
            // Return UX §13: F4 cycles the cockpit's panel lighting (right-drag, Backspace and the wheel are the camera's verbs).
            _panelLighting = Button("PanelLighting", "<Keyboard>/f4");
            _confirm = Button("Confirm", "<Keyboard>/enter");
            _confirm.AddBinding("<Keyboard>/numpadEnter");
            // Living-vehicle UX §11.2: F5 quicksaves, F9 loads the newest save of the flight (two presses).
            _quicksave = Button("Quicksave", "<Keyboard>/f5");
            _quickload = Button("Quickload", "<Keyboard>/f9");

            _orbitButton = Button("Orbit", "<Mouse>/rightButton");
            _pointerDelta = _map.AddAction("PointerDelta", InputActionType.Value, "<Mouse>/delta");
            _scroll = _map.AddAction("Scroll", InputActionType.Value, "<Mouse>/scroll/y");
            // Alt (Option on macOS), not Shift: Shift is throttle up. Alt with the wheel never meets Alt with a digit (holds).
            _fastZoom = Button("FastZoom", "<Keyboard>/alt");

            // Planning (planning UX §9). B replaces the M1 spec's N (reserved for translation); Del deletes (Backspace stays
            // camera reset); arrows and PgUp/PgDn nudge the selected node — unbound in flight, so one meaning per view.
            _addNode = Button("AddNode", "<Keyboard>/b");
            _target = Button("Target", "<Keyboard>/y");
            _deleteNode = Button("DeleteNode", "<Keyboard>/delete");
            // A Mac keyboard's "delete" is Backspace (first-session checklist): it deletes the selected node too. Backspace is also CameraReset,
            // which the sandbox reads as well (the orbit camera's and the cockpit head's recentre): one press does both.
            _deleteNode.AddBinding("<Keyboard>/backspace");
            _nudges[(int)PlanningNudge.Prograde] = Button("NudgePrograde", "<Keyboard>/upArrow");
            _nudges[(int)PlanningNudge.Retrograde] = Button("NudgeRetrograde", "<Keyboard>/downArrow");
            _nudges[(int)PlanningNudge.RadialOut] = Button("NudgeRadialOut", "<Keyboard>/rightArrow");
            _nudges[(int)PlanningNudge.RadialIn] = Button("NudgeRadialIn", "<Keyboard>/leftArrow");
            _nudges[(int)PlanningNudge.Normal] = Button("NudgeNormal", "<Keyboard>/pageUp");
            _nudges[(int)PlanningNudge.AntiNormal] = Button("NudgeAntiNormal", "<Keyboard>/pageDown");
            _earlier = Button("NodeEarlier", "<Keyboard>/leftBracket");
            _later = Button("NodeLater", "<Keyboard>/rightBracket");
            _orbitEarlier = Button("NodeOrbitEarlier", "<Keyboard>/minus");
            _orbitLater = Button("NodeOrbitLater", "<Keyboard>/equals");
            _warpToEvent = Button("WarpToEvent", "<Keyboard>/semicolon");
            _grid = Button("MapGrid", "<Keyboard>/f3");
            _frameMap = Button("MapFrame", "<Keyboard>/home");

            _pointerPosition = _map.AddAction("PointerPosition", InputActionType.PassThrough, "<Pointer>/position");
            _primary = Button("Primary", "<Mouse>/leftButton");
            _doubleClick = _map.AddAction("DoubleClick", InputActionType.Button, "<Mouse>/leftButton", "multiTap(tapCount=2,tapTime=0.3)");

            _map.Enable();
        }

        FlightInputFrame IFlightInput.Read()
        {
            int hold = -1;
            bool alt = _fastZoom.IsPressed();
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
                _stability.WasPressedThisFrame(), _fine.IsPressed(), hold, _ascent.WasPressedThisFrame(), _programSelect.WasPressedThisFrame(),
                _gear.WasPressedThisFrame() && !alt, Step(PlanningNudge.Prograde, PlanningNudge.Retrograde), Step(PlanningNudge.RadialIn, PlanningNudge.RadialOut),
                alt, _hint.WasPressedThisFrame(), _chutes.WasPressedThisFrame() && !alt,
                _chutes.WasPressedThisFrame() && alt, _gear.WasPressedThisFrame() && alt, _antenna.WasPressedThisFrame() && alt,
                _addNode.WasPressedThisFrame() && alt, _systems.WasPressedThisFrame());
        }

        /// <summary>
        /// The arrows as a redesignation step this frame (planning UX §9: arrows redesignate in the flight view, nudge the node on the
        /// map — the readers decide by view): +1 for <paramref name="plus"/>, −1 for <paramref name="minus"/>.
        /// </summary>
        int Step(PlanningNudge plus, PlanningNudge minus)
        {
            return (_nudges[(int)plus].WasPressedThisFrame() ? 1 : 0) - (_nudges[(int)minus].WasPressedThisFrame() ? 1 : 0);
        }

        SessionInputFrame ISessionInput.Read()
        {
            return new SessionInputFrame(
                _warpUp.WasPressedThisFrame(), _warpDown.WasPressedThisFrame(), _warpReset.WasPressedThisFrame(),
                _map2.WasPressedThisFrame(), _pause.WasPressedThisFrame(), _hideHud.WasPressedThisFrame(),
                _frame.WasPressedThisFrame(), _cameraMode.WasPressedThisFrame(), _cameraReset.WasPressedThisFrame(),
                _focusNext.WasPressedThisFrame(), _focusPrevious.WasPressedThisFrame(), _revert.WasPressedThisFrame(), _menu.WasPressedThisFrame(),
                _panelLighting.WasPressedThisFrame(), _confirm.WasPressedThisFrame(), _quicksave.WasPressedThisFrame(), _quickload.WasPressedThisFrame());
        }

        /// <summary>
        /// The key reference's flight, map and cockpit rows (living-vehicle UX §12): each action's label from <see cref="KeyReferenceLabels"/>
        /// and its keys as the Input System names them on the current keyboard layout.
        /// </summary>
        public void DescribeKeys(System.Collections.Generic.List<KeyReferenceRow> rows) => KeyReferenceLabels.DescribeFlight(_map, rows);

        /// <summary>
        /// The wheel as notches, by its delta not its event count (first-session checklist): ±120 per notch on Windows, ~±1 on a mac
        /// mouse, small fractions on a trackpad — clamped per frame so a trackpad fling cannot jump the zoom or a node.
        /// </summary>
        static float Notches(float scroll) => Mathf.Clamp(Mathf.Abs(scroll) > 10f ? scroll / 120f : scroll, -MaxNotchesPerFrame, MaxNotchesPerFrame);

        /// <summary>The most wheel notches one frame passes on.</summary>
        const float MaxNotchesPerFrame = 3f;

        CameraInputFrame ICameraInput.Read()
        {
            Vector2 delta = _orbitButton.IsPressed() ? _pointerDelta.ReadValue<Vector2>() : Vector2.zero;
            // One wheel notch reports ±120 on Windows and ±1-ish on macOS trackpads: normalise by sign and magnitude.
            float scroll = _scroll.ReadValue<float>();
            float notches = Notches(scroll);
            return new CameraInputFrame(delta, notches, _fastZoom.IsPressed());
        }

        PlanningInputFrame IPlanningInput.Read()
        {
            int pressed = 0, held = 0;
            for (int i = 0; i < _nudges.Length; i++)
            {
                if (_nudges[i].WasPressedThisFrame())
                {
                    pressed |= 1 << i;
                }

                if (_nudges[i].IsPressed())
                {
                    held |= 1 << i;
                }
            }

            return new PlanningInputFrame(
                _addNode.WasPressedThisFrame() && !_fastZoom.IsPressed(), _target.WasPressedThisFrame(), _deleteNode.WasPressedThisFrame(), pressed, held,
                _earlier.WasPressedThisFrame(), _later.WasPressedThisFrame(), _orbitEarlier.WasPressedThisFrame(), _orbitLater.WasPressedThisFrame(),
                _warpToEvent.WasPressedThisFrame(), _grid.WasPressedThisFrame(), _frameMap.WasPressedThisFrame(), _fastZoom.IsPressed(), _fine.IsPressed());
        }

        PointerFrame IPointerInput.Read()
        {
            float scroll = _scroll.ReadValue<float>();
            float notches = Notches(scroll);
            return new PointerFrame(_pointerPosition.ReadValue<Vector2>(), _primary.WasPressedThisFrame(), _primary.WasReleasedThisFrame(),
                _primary.IsPressed(), _doubleClick.WasPerformedThisFrame(), notches);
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
