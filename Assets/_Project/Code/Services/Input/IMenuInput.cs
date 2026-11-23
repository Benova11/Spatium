using System;
using UnityEngine.InputSystem;

namespace Spatium.Services.Input
{
    /// <summary>A modal screen's keys pressed this frame (the save and settings screens, living-vehicle UX §11.3, §12): list navigation and its verbs.</summary>
    public readonly struct MenuInputFrame
    {
        public MenuInputFrame(bool up, bool down, bool confirm, bool delete, bool back)
        {
            Up = up;
            Down = down;
            Confirm = confirm;
            Delete = delete;
            Back = back;
        }

        public bool Up { get; }
        public bool Down { get; }

        /// <summary><c>Enter</c>: the screen's default action (load, save).</summary>
        public bool Confirm { get; }

        /// <summary><c>Del</c> (and a Mac's <c>delete</c>, Backspace): delete the selected save.</summary>
        public bool Delete { get; }

        /// <summary><c>Esc</c>: step back a layer (read by the screen's owner: the flight menu, the entry screen).</summary>
        public bool Back { get; }
    }

    /// <summary>The modal screens' keys, wrapped (rules §10). Read only while a screen is up; the scene's keys are gated off meanwhile.</summary>
    public interface IMenuInput
    {
        MenuInputFrame Read();
    }

    /// <summary>The Input System adapter for the modal screens: its own small map (arrows, Enter, Del, Esc), disposed with its scope.</summary>
    public sealed class InputSystemMenuControls : IMenuInput, IDisposable
    {
        readonly InputActionMap _map = new InputActionMap("Menu");
        readonly InputAction _up, _down, _confirm, _delete, _back;

        public InputSystemMenuControls()
        {
            _up = _map.AddAction("MenuUp", InputActionType.Button, "<Keyboard>/upArrow");
            _down = _map.AddAction("MenuDown", InputActionType.Button, "<Keyboard>/downArrow");
            _confirm = _map.AddAction("MenuConfirm", InputActionType.Button, "<Keyboard>/enter");
            _confirm.AddBinding("<Keyboard>/numpadEnter");
            _delete = _map.AddAction("MenuDelete", InputActionType.Button, "<Keyboard>/delete");
            _delete.AddBinding("<Keyboard>/backspace");
            _back = _map.AddAction("MenuBack", InputActionType.Button, "<Keyboard>/escape");
            _map.Enable();
        }

        public MenuInputFrame Read() => new MenuInputFrame(_up.WasPressedThisFrame(), _down.WasPressedThisFrame(), _confirm.WasPressedThisFrame(),
            _delete.WasPressedThisFrame(), _back.WasPressedThisFrame());

        public void Dispose()
        {
            _map.Disable();
            _map.Dispose();
        }
    }
}
