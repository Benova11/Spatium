using System;
using UnityEngine.InputSystem;

namespace Spatium.Services.Input
{
    /// <summary>The company screens' keys pressed this frame (UX year-one §1.1; defaults, rebinding comes with the settings page).</summary>
    public readonly struct CompanyInputFrame
    {
        public CompanyInputFrame(bool run, bool board, bool design, bool record, bool watch, bool back) : this(run, board, design, record, watch, back, false, false)
        {
        }

        public CompanyInputFrame(bool run, bool board, bool design, bool record, bool watch, bool back, bool jobs, bool stop)
        {
            Jobs = jobs;
            Stop = stop;
            Run = run;
            Board = board;
            Design = design;
            Record = record;
            Watch = watch;
            Back = back;
        }

        /// <summary><c>Enter</c>: the primary action — on the Board, run to the next event.</summary>
        public bool Run { get; }

        /// <summary><c>B</c>.</summary>
        public bool Board { get; }

        /// <summary><c>D</c>.</summary>
        public bool Design { get; }

        /// <summary><c>R</c>.</summary>
        public bool Record { get; }

        /// <summary><c>W</c>.</summary>
        public bool Watch { get; }

        /// <summary><c>Esc</c>: back a layer; from the Board, to the title screen.</summary>
        public bool Back { get; }

        /// <summary><c>J</c>: Jobs and the Manifest.</summary>
        public bool Jobs { get; }

        /// <summary><c>Space</c> or <c>/</c>: stops time running.</summary>
        public bool Stop { get; }
    }

    /// <summary>The company screens' keys, wrapped (rules §10).</summary>
    public interface ICompanyInput
    {
        CompanyInputFrame Read();
    }

    /// <summary>
    /// The Input System adapter for the company screens: its own small map, disposed with its scope. While a line of text has the
    /// keyboard (<see cref="IKeyboardCapture"/>) it reads nothing as pressed.
    /// </summary>
    public sealed class InputSystemCompanyControls : ICompanyInput, IDisposable
    {
        readonly InputActionMap _map = new InputActionMap("Company");
        readonly InputAction _run, _board, _design, _record, _watch, _back, _jobs, _stop;
        readonly IKeyboardCapture _keyboard;

        public InputSystemCompanyControls(IKeyboardCapture keyboard)
        {
            _keyboard = keyboard ?? throw new ArgumentNullException(nameof(keyboard));
            _run = _map.AddAction("CompanyRun", InputActionType.Button, "<Keyboard>/enter");
            _run.AddBinding("<Keyboard>/numpadEnter");
            _board = _map.AddAction("CompanyBoard", InputActionType.Button, "<Keyboard>/b");
            _design = _map.AddAction("CompanyDesign", InputActionType.Button, "<Keyboard>/d");
            _record = _map.AddAction("CompanyRecord", InputActionType.Button, "<Keyboard>/r");
            _watch = _map.AddAction("CompanyWatch", InputActionType.Button, "<Keyboard>/w");
            _back = _map.AddAction("CompanyBack", InputActionType.Button, "<Keyboard>/escape");
            _jobs = _map.AddAction("CompanyJobs", InputActionType.Button, "<Keyboard>/j");
            _stop = _map.AddAction("CompanyStop", InputActionType.Button, "<Keyboard>/space");
            _stop.AddBinding("<Keyboard>/slash");
            _map.Enable();
        }

        public CompanyInputFrame Read() => _keyboard.Captured ? default : new CompanyInputFrame(_run.WasPressedThisFrame(), _board.WasPressedThisFrame(), _design.WasPressedThisFrame(),
            _record.WasPressedThisFrame(), _watch.WasPressedThisFrame(), _back.WasPressedThisFrame(), _jobs.WasPressedThisFrame(), _stop.WasPressedThisFrame());

        public void Dispose()
        {
            _map.Disable();
            _map.Dispose();
        }
    }
}
