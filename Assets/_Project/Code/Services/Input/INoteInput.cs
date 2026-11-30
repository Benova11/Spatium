using System;
using UnityEngine.InputSystem;

namespace Spatium.Services.Input
{
    /// <summary>
    /// Whether a line of text being typed has the keyboard (the playtest note, S8 T7): while it does, the screens' own keys are not
    /// read as keys — the adapters that wrap them answer "nothing pressed".
    /// </summary>
    public interface IKeyboardCapture
    {
        bool Captured { get; }
    }

    /// <summary>Taken and given back by whoever opens the text line.</summary>
    public interface IKeyboardCaptureControl
    {
        void Capture();

        void Release();
    }

    public sealed class KeyboardCapture : IKeyboardCapture, IKeyboardCaptureControl
    {
        public bool Captured { get; private set; }

        public void Capture() => Captured = true;

        public void Release() => Captured = false;
    }

    /// <summary>The note key (<c>F8</c>), wrapped (rules §10).</summary>
    public interface INoteInput
    {
        /// <summary>True on the frame <c>F8</c> went down.</summary>
        bool OpenPressed();
    }

    /// <summary>The Input System adapter for the note key: its own one-action map, disposed with its scope.</summary>
    public sealed class InputSystemNoteControls : INoteInput, IDisposable
    {
        readonly InputActionMap _map = new InputActionMap("Note");
        readonly InputAction _open;

        public InputSystemNoteControls()
        {
            _open = _map.AddAction("NoteOpen", InputActionType.Button, "<Keyboard>/f8");
            _map.Enable();
        }

        public bool OpenPressed() => _open.WasPressedThisFrame();

        public void Dispose()
        {
            _map.Disable();
            _map.Dispose();
        }
    }
}
