using System;
using UnityEngine.InputSystem;

namespace Spatium.Services.Input
{
    /// <summary>One frame of the Watch screen's keys (year-one UX §1.1, §5.3): a spectator's, never the vehicle's.</summary>
    public readonly struct WatchInputFrame
    {
        public WatchInputFrame(bool primary, bool nextBeat, bool result, bool camera, bool leave, bool flightKey)
        {
            Primary = primary;
            NextBeat = nextBeat;
            Result = result;
            Camera = camera;
            Leave = leave;
            FlightKey = flightKey;
        }

        /// <summary><c>Enter</c>: the primary action (watch the launch; go to the Board).</summary>
        public bool Primary { get; }

        /// <summary><c>N</c> / <c>→</c>: skip to the next chapter.</summary>
        public bool NextBeat { get; }

        /// <summary><c>End</c>: skip to the result.</summary>
        public bool Result { get; }

        /// <summary><c>V</c>: the next camera (the flight camera's key in the Test Range).</summary>
        public bool Camera { get; }

        /// <summary><c>B</c> / <c>Esc</c>: leave for the Board.</summary>
        public bool Leave { get; }

        /// <summary>A flight key was pressed (<c>WASD</c>, the throttle keys, <c>Space</c>): dead here; the screen says so once.</summary>
        public bool FlightKey { get; }
    }

    /// <summary>The Watch screen's keys this frame.</summary>
    public interface IWatchInput
    {
        WatchInputFrame Read();
    }

    /// <summary>
    /// The Input System adapter for the Watch screen: its own small map, disposed with its scope. While a line of text has the
    /// keyboard (<see cref="IKeyboardCapture"/>: the playtest note) it reads nothing as pressed.
    /// </summary>
    public sealed class InputSystemWatchControls : IWatchInput, IDisposable
    {
        readonly InputActionMap _map = new InputActionMap("Watch");
        readonly InputAction _primary, _next, _result, _camera, _leave, _flight;
        readonly IKeyboardCapture _keyboard;

        public InputSystemWatchControls(IKeyboardCapture keyboard)
        {
            _keyboard = keyboard ?? throw new ArgumentNullException(nameof(keyboard));
            _primary = _map.AddAction("WatchPrimary", InputActionType.Button, "<Keyboard>/enter");
            _primary.AddBinding("<Keyboard>/numpadEnter");
            _next = _map.AddAction("WatchNext", InputActionType.Button, "<Keyboard>/n");
            _next.AddBinding("<Keyboard>/rightArrow");
            _result = _map.AddAction("WatchResult", InputActionType.Button, "<Keyboard>/end");
            _camera = _map.AddAction("WatchCamera", InputActionType.Button, "<Keyboard>/v");
            _leave = _map.AddAction("WatchLeave", InputActionType.Button, "<Keyboard>/b");
            _leave.AddBinding("<Keyboard>/escape");
            _flight = _map.AddAction("WatchFlightKey", InputActionType.Button, "<Keyboard>/w");
            _flight.AddBinding("<Keyboard>/a");
            _flight.AddBinding("<Keyboard>/s");
            _flight.AddBinding("<Keyboard>/d");
            _flight.AddBinding("<Keyboard>/space");
            _flight.AddBinding("<Keyboard>/leftShift");
            _flight.AddBinding("<Keyboard>/leftCtrl");
            _flight.AddBinding("<Keyboard>/z");
            _flight.AddBinding("<Keyboard>/x");
            _map.Enable();
        }

        public WatchInputFrame Read() => _keyboard.Captured ? default : new WatchInputFrame(_primary.WasPressedThisFrame(), _next.WasPressedThisFrame(), _result.WasPressedThisFrame(),
            _camera.WasPressedThisFrame(), _leave.WasPressedThisFrame(), _flight.WasPressedThisFrame());

        public void Dispose()
        {
            _map.Disable();
            _map.Dispose();
        }
    }
}
