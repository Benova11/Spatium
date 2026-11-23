using System;
using Spatium.Services.Time;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Spatium.Services.Input
{
    /// <summary>
    /// The Input System adapter for the assembly hall: its own action map (vehicle-assembly UX spec §5), built in code,
    /// keyboard and mouse. Shared verbs keep their flight keys (camera, rotation axes, fine control, <c>Esc</c>, <c>F2</c>,
    /// <c>Home</c>, <c>Backspace</c>); flight-only keys are not bound. Chords are matched exactly on <c>Ctrl</c>/<c>Cmd</c> and
    /// <c>Shift</c>, so <c>D</c> yaws and <c>Ctrl+D</c> duplicates. The map is disabled and disposed with the hall's scope.
    /// </summary>
    public sealed class InputSystemAssemblyControls : IAssemblyInput, ICameraInput, IKeyReferenceSource, IDisposable
    {
        /// <summary>A right button released after moving less than this (pixels) is a click, not an orbit.</summary>
        const float ClickSlopPixels = 4f;

        readonly struct Chord
        {
            public Chord(InputAction key, bool control, bool shift, AssemblyAction action)
            {
                Key = key;
                Control = control;
                Shift = shift;
                Action = action;
            }

            public InputAction Key { get; }
            public bool Control { get; }
            public bool Shift { get; }
            public AssemblyAction Action { get; }
        }

        readonly InputActionMap _map = new InputActionMap("Assembly");
        readonly Chord[] _chords;
        readonly InputAction _position, _delta, _primary, _secondary, _middle, _scroll;
        readonly InputAction _shift, _control, _alt, _fine, _heightUp, _heightDown;

        readonly ITimeProvider _time;
        float _secondaryTravel;
        int _readFrame = -1;
        AssemblyInputFrame _frame;

        public InputSystemAssemblyControls(ITimeProvider time)
        {
            _time = time;
            _position = _map.AddAction("PointerPosition", InputActionType.PassThrough, "<Pointer>/position");
            _delta = _map.AddAction("PointerDelta", InputActionType.PassThrough, "<Pointer>/delta");
            _primary = Button("Primary", "<Mouse>/leftButton");
            _secondary = Button("Secondary", "<Mouse>/rightButton");
            _middle = Button("Middle", "<Mouse>/middleButton");
            _scroll = _map.AddAction("Scroll", InputActionType.PassThrough, "<Mouse>/scroll/y");

            _shift = Button("Shift", "<Keyboard>/shift");
            _control = Button("Control", "<Keyboard>/ctrl");
            _control.AddBinding("<Keyboard>/leftMeta");
            _control.AddBinding("<Keyboard>/rightMeta");
            _alt = Button("Alt", "<Keyboard>/alt");
            _fine = Button("Fine", "<Keyboard>/capsLock");
            _heightUp = Button("HeightUp", "<Keyboard>/pageUp");
            _heightDown = Button("HeightDown", "<Keyboard>/pageDown");

            InputAction w = Button("W", "<Keyboard>/w"), s = Button("S", "<Keyboard>/s"), a = Button("A", "<Keyboard>/a");
            InputAction d = Button("D", "<Keyboard>/d"), q = Button("Q", "<Keyboard>/q"), e = Button("E", "<Keyboard>/e");
            InputAction y = Button("Y", "<Keyboard>/y"), u = Button("U", "<Keyboard>/u"), c = Button("C", "<Keyboard>/c");
            InputAction z = Button("Z", "<Keyboard>/z"), f = Button("F", "<Keyboard>/f"), n = Button("N", "<Keyboard>/n");
            InputAction o = Button("O", "<Keyboard>/o");
            InputAction backspace = Button("Backspace", "<Keyboard>/backspace");
            InputAction escape = Button("Escape", "<Keyboard>/escape");
            InputAction delete = Button("Delete", "<Keyboard>/delete");
            InputAction home = Button("Home", "<Keyboard>/home");
            InputAction enter = Button("Enter", "<Keyboard>/enter");
            enter.AddBinding("<Keyboard>/numpadEnter");
            InputAction f2 = Button("F2", "<Keyboard>/f2"), f3 = Button("F3", "<Keyboard>/f3"), f4 = Button("F4", "<Keyboard>/f4");
            InputAction f6 = Button("F6", "<Keyboard>/f6"), f7 = Button("F7", "<Keyboard>/f7");

            _chords = new[]
            {
                new Chord(w, false, false, AssemblyAction.PitchDown),
                new Chord(s, false, false, AssemblyAction.PitchUp),
                new Chord(a, false, false, AssemblyAction.YawLeft),
                new Chord(d, false, false, AssemblyAction.YawRight),
                new Chord(q, false, false, AssemblyAction.RollLeft),
                new Chord(e, false, false, AssemblyAction.RollRight),
                new Chord(backspace, true, false, AssemblyAction.ResetRotation),
                new Chord(y, false, false, AssemblyAction.SymmetryNext),
                new Chord(y, false, true, AssemblyAction.SymmetryPrevious),
                new Chord(u, false, false, AssemblyAction.Mirror),
                new Chord(c, false, false, AssemblyAction.AngleSnap),
                new Chord(escape, false, false, AssemblyAction.Cancel),
                new Chord(d, true, false, AssemblyAction.Duplicate),
                new Chord(delete, false, false, AssemblyAction.Delete),
                new Chord(z, true, false, AssemblyAction.Undo),
                new Chord(z, true, true, AssemblyAction.Redo),
                new Chord(y, true, false, AssemblyAction.Redo),
                new Chord(f, false, false, AssemblyAction.FrameSelection),
                new Chord(home, false, false, AssemblyAction.FrameAll),
                new Chord(backspace, false, false, AssemblyAction.CameraReset),
                new Chord(enter, true, false, AssemblyAction.Launch),
                new Chord(f2, false, false, AssemblyAction.HideUi),
                new Chord(f3, false, false, AssemblyAction.OverlayCentres),
                new Chord(f4, false, false, AssemblyAction.OverlayLoads),
                new Chord(f6, false, false, AssemblyAction.OverlayNodes),
                new Chord(f7, false, false, AssemblyAction.OverlaySymmetry),
                new Chord(n, true, false, AssemblyAction.NewCraft),
                new Chord(o, true, false, AssemblyAction.OpenCraft),
                new Chord(s, true, false, AssemblyAction.SaveCraft),
                new Chord(s, true, true, AssemblyAction.SaveCraftAs),
                new Chord(f, true, false, AssemblyAction.Search),
            };

            _map.Enable();
        }

        /// <summary>The key reference's Assembly rows (living-vehicle UX §12): one per action, its chords joined (<c>Ctrl/Cmd+Shift+Z or Ctrl/Cmd+Y</c>).</summary>
        public void DescribeKeys(System.Collections.Generic.List<KeyReferenceRow> rows)
        {
            int first = rows.Count;
            foreach (Chord chord in _chords)
            {
                string label = KeyReferenceLabels.AssemblyLabel(chord.Action);
                string keys = KeyReferenceLabels.Chord(chord.Key, chord.Control, chord.Shift);
                int same = rows.FindIndex(first, r => r.Action == label);
                if (same >= 0)
                {
                    rows[same] = new KeyReferenceRow(KeyReferenceLabels.Assembly, label, rows[same].Keys + " or " + keys);
                }
                else
                {
                    rows.Add(new KeyReferenceRow(KeyReferenceLabels.Assembly, label, keys));
                }
            }
        }

        /// <summary>Read once per frame; a second read in the same frame returns the same values (the click detection keeps state).</summary>
        AssemblyInputFrame IAssemblyInput.Read()
        {
            int frame = _time.FrameCount;
            if (frame != _readFrame)
            {
                _readFrame = frame;
                _frame = Sample();
            }

            return _frame;
        }

        CameraInputFrame ICameraInput.Read()
        {
            bool control = _control.IsPressed();
            bool shift = _shift.IsPressed();
            Vector2 orbit = _secondary.IsPressed() && !control ? _delta.ReadValue<Vector2>() : Vector2.zero;
            // Shift+wheel moves along the stack (the hall's own pan), so it does not zoom.
            float notches = shift ? 0f : Notches();
            return new CameraInputFrame(orbit, notches, _alt.IsPressed());
        }

        AssemblyInputFrame Sample()
        {
            bool control = _control.IsPressed();
            bool shift = _shift.IsPressed();
            AssemblyAction pressed = AssemblyAction.None;
            for (int i = 0; i < _chords.Length; i++)
            {
                Chord chord = _chords[i];
                if (chord.Control == control && chord.Shift == shift && chord.Key.WasPressedThisFrame())
                {
                    pressed |= chord.Action;
                }
            }

            AssemblyModifiers modifiers = (shift ? AssemblyModifiers.Shift : 0) | (control ? AssemblyModifiers.Control : 0)
                | (_alt.IsPressed() ? AssemblyModifiers.Alt : 0) | (_fine.IsPressed() ? AssemblyModifiers.Fine : 0);

            Vector2 delta = _delta.ReadValue<Vector2>();
            if (_secondary.WasPressedThisFrame())
            {
                _secondaryTravel = 0f;
            }

            if (_secondary.IsPressed())
            {
                _secondaryTravel += delta.magnitude;
            }

            bool secondaryClicked = _secondary.WasReleasedThisFrame() && _secondaryTravel < ClickSlopPixels;
            bool panning = _middle.IsPressed() || (control && _secondary.IsPressed());
            var pointer = new AssemblyPointerFrame(
                _position.ReadValue<Vector2>(), _primary.WasPressedThisFrame(), _primary.WasReleasedThisFrame(), _primary.IsPressed(),
                secondaryClicked, panning ? delta : Vector2.zero, Notches());

            float height = (_heightUp.IsPressed() ? 1f : 0f) - (_heightDown.IsPressed() ? 1f : 0f);
            return new AssemblyInputFrame(pressed, pointer, modifiers, height);
        }

        /// <summary>One wheel notch reports ±120 on Windows and ±1-ish on macOS trackpads: normalised as the flight camera does.</summary>
        float Notches()
        {
            float scroll = _scroll.ReadValue<float>();
            return Mathf.Abs(scroll) > 10f ? scroll / 120f : scroll;
        }

        public void Dispose()
        {
            _map.Disable();
            _map.Dispose();
        }

        InputAction Button(string name, string binding)
        {
            return _map.AddAction(name, InputActionType.Button, binding);
        }
    }
}
