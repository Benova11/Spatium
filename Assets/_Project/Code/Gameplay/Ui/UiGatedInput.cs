using Spatium.Services.Input;
using Spatium.Services.Time;

namespace Spatium.Gameplay.Ui
{
    /// <summary>
    /// The sandbox's keys, gated by its UI in one place (<see cref="IUiGate"/>): a decorator over the input wrappers, registered as
    /// <see cref="IFlightInput"/>, <see cref="ISessionInput"/>, <see cref="ICameraInput"/> and <see cref="IPlanningInput"/>, so no
    /// consumer checks the gate itself.
    /// <list type="bullet">
    /// <item><b>A text field has the keyboard</b> (<see cref="IUiGate.HasKeyboard"/>, now or at the previous frame's sample — the UI
    /// may have handled the key that blurred it before this frame's presenters run): every flight, session and planning key reads
    /// as not pressed, and the camera keeps its pointer orbit and wheel but loses the fast-zoom key. <c>Esc</c> releases the field
    /// (<see cref="IUiKeyboardRelease"/>: the entry reverts) and does not reach the flight menu.</item>
    /// <item><b>A modal layer is up</b> (<see cref="IUiGate.IsModal"/>, the flight menu): no scene key acts, except <c>Esc</c>,
    /// which reaches the menu so it can close; the camera does not move.</item>
    /// </list>
    /// The gate is sampled once a frame (<see cref="ITimeProvider.FrameCount"/>), at the first read.
    /// </summary>
    public sealed class UiGatedInput : IFlightInput, ISessionInput, ICameraInput, IPlanningInput
    {
        static readonly FlightInputFrame NoFlight = new FlightInputFrame(0f, 0f, 0f, 0f, false, false, false, false, false, -1, false);
        static readonly SessionInputFrame MenuOnly =
            new SessionInputFrame(false, false, false, false, false, false, false, false, false, false, false, false, menu: true);

        readonly IFlightInput _flight;
        readonly ISessionInput _session;
        readonly ICameraInput _camera;
        readonly IPlanningInput _planning;
        readonly IUiGate _ui;
        readonly IUiKeyboardRelease _release;
        readonly ITimeProvider _time;

        int _sampledFrame = int.MinValue;
        bool _heldLastSample;
        bool _keysToUi;
        bool _modal;

        public UiGatedInput(IFlightInput flight, ISessionInput session, ICameraInput camera, IPlanningInput planning, IUiGate ui,
            IUiKeyboardRelease release, ITimeProvider time)
        {
            _flight = flight;
            _session = session;
            _camera = camera;
            _planning = planning;
            _ui = ui;
            _release = release;
            _time = time;
        }

        FlightInputFrame IFlightInput.Read()
        {
            Sample();
            return _keysToUi || _modal ? NoFlight : _flight.Read();
        }

        SessionInputFrame ISessionInput.Read()
        {
            Sample();
            if (_keysToUi)
            {
                return default;
            }

            SessionInputFrame frame = _session.Read();
            return !_modal ? frame : frame.Menu ? MenuOnly : default;
        }

        CameraInputFrame ICameraInput.Read()
        {
            Sample();
            if (_modal)
            {
                return default;
            }

            CameraInputFrame frame = _camera.Read();
            return _keysToUi ? new CameraInputFrame(frame.OrbitDelta, frame.ZoomNotches, false) : frame;
        }

        PlanningInputFrame IPlanningInput.Read()
        {
            Sample();
            return _keysToUi || _modal ? default : _planning.Read();
        }

        /// <summary>Reads the gate once a frame; <c>Esc</c> while a field has the keyboard releases it here.</summary>
        void Sample()
        {
            int frame = _time.FrameCount;
            if (frame == _sampledFrame)
            {
                return;
            }

            _sampledFrame = frame;
            bool held = _ui.HasKeyboard;
            _keysToUi = held || _heldLastSample;
            _heldLastSample = held;
            _modal = _ui.IsModal;
            if (held && _session.Read().Menu)
            {
                _release.ReleaseKeyboard();
            }
        }
    }
}
