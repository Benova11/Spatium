using NUnit.Framework;
using Spatium.Core.Simulation;
using Spatium.Gameplay.Session;
using Spatium.Gameplay.Ui;
using Spatium.Services.Input;
using Spatium.Services.Time;
using Spatium.Tests.EditMode.Gameplay.Support;
using UnityEngine;

namespace Spatium.Tests.EditMode.Gameplay.Session
{
    /// <summary>
    /// The sandbox's keys gated by its UI in one place (review gate 4, blocker): while a node field has the keyboard, typing
    /// <c>12.5</c>, Backspace, Shift or Space acts on nothing — no warp, camera, flight, planning or menu action — and <c>Esc</c>
    /// releases the field instead of opening the menu; while the flight menu is up only its <c>Esc</c> gets through.
    /// </summary>
    public sealed class UiGatedInputTests
    {
        static readonly SimulationSettings Settings = new SimulationSettings(0.02, 12, new[] { 1.0, 2.0, 4.0 }, new[] { 10.0, 100.0 });

        FakeGate _gate;
        Frames _time;
        AllKeys _keys;
        UiGatedInput _input;

        [SetUp]
        public void SetUp()
        {
            _gate = new FakeGate();
            _time = new Frames();
            _keys = new AllKeys();
            _input = new UiGatedInput(_keys, _keys, _keys, _keys, _gate, _gate, _time);
        }

        [Test]
        public void While_a_field_has_the_keyboard_no_key_reaches_warp_camera_flight_planning_or_the_menu()
        {
            _gate.HasKeyboard = true;
            var clock = new ImmediateClock();
            var warp = new WarpPresenter(_input, clock, Settings);
            _keys.Session = new SessionInputFrame(true, false, false, true, true, true, true, true, true, true, true, true, menu: false);

            warp.Present(1f / 60f);
            Assert.That(clock.RequestedWarpRate, Is.EqualTo(1.0), "'.' typed into the field does not warp");

            SessionInputFrame session = ((ISessionInput)_input).Read();
            Assert.That(session.WarpUp || session.CameraReset || session.MapToggle || session.Pause || session.RevertToLaunch || session.Menu, Is.False);

            FlightInputFrame flight = ((IFlightInput)_input).Read();
            Assert.That(flight.ThrottleRate, Is.EqualTo(0f), "Shift typed (a capital) is not throttle up");
            Assert.That(flight.Stage || flight.ThrottleFull || flight.AscentToggle, Is.False, "Space is not staging");
            Assert.That(flight.HoldSelection, Is.EqualTo(-1), "no hold key: not 'hold off'");

            PlanningInputFrame planning = ((IPlanningInput)_input).Read();
            Assert.That(planning.NudgePressed | planning.NudgeHeld, Is.Zero, "arrows move the caret, not the node");
            Assert.That(planning.WarpToEvent || planning.DeleteNode || planning.AddNode, Is.False);

            CameraInputFrame camera = ((ICameraInput)_input).Read();
            Assert.That(camera.FastZoom, Is.False);
            Assert.That(camera.OrbitDelta, Is.EqualTo(_keys.Camera.OrbitDelta), "the pointer still orbits the camera");
            Assert.That(_gate.Released, Is.Zero, "only Esc releases the field");
        }

        [Test]
        public void Esc_while_typing_releases_the_field_and_does_not_reach_the_menu()
        {
            _gate.HasKeyboard = true;
            _keys.Session = new SessionInputFrame(false, false, false, false, false, false, false, false, false, false, false, false, menu: true);

            Assert.That(((ISessionInput)_input).Read().Menu, Is.False, "Esc is the field's");
            Assert.That(_gate.Released, Is.EqualTo(1), "Esc reverts and blurs the field");

            // The field let go of the keyboard; Esc's frame — or the UI's handling of it first — must still not open the menu.
            _gate.HasKeyboard = false;
            _time.FrameCount++;
            Assert.That(((ISessionInput)_input).Read().Menu, Is.False, "the frame the field blurred keeps its keys");

            _time.FrameCount++;
            Assert.That(((ISessionInput)_input).Read().Menu, Is.True, "the next Esc is the menu's");
            Assert.That(_gate.Released, Is.EqualTo(1));
        }

        [Test]
        public void While_the_menu_is_up_only_its_Esc_gets_through()
        {
            _gate.IsModal = true;
            _keys.Session = new SessionInputFrame(true, false, false, true, true, false, false, false, true, false, false, true, menu: true);

            SessionInputFrame session = ((ISessionInput)_input).Read();
            Assert.That(session.Menu, Is.True, "Esc closes the menu");
            Assert.That(session.WarpUp || session.Pause || session.MapToggle || session.CameraReset || session.RevertToLaunch, Is.False);
            Assert.That(((IFlightInput)_input).Read().Stage, Is.False);
            Assert.That(((ICameraInput)_input).Read().OrbitDelta, Is.EqualTo(Vector2.zero));
        }

        sealed class FakeGate : IUiGate, IUiKeyboardRelease
        {
            public bool HasKeyboard { get; set; }
            public bool IsModal { get; set; }
            public int Released { get; private set; }
            public bool IsPointerOverUi(Vector2 screenPosition, Vector2 viewportSize) => false;
            public void ReleaseKeyboard() => Released++;
        }

        sealed class Frames : ITimeProvider
        {
            public float DeltaTime => 1f / 60f;
            public float UnscaledDeltaTime => 1f / 60f;
            public double RealtimeSinceStartup => 0;
            public int FrameCount { get; set; }
        }

        /// <summary>Every key the test names is down.</summary>
        sealed class AllKeys : IFlightInput, ISessionInput, ICameraInput, IPlanningInput
        {
            public SessionInputFrame Session;
            public readonly CameraInputFrame Camera = new CameraInputFrame(new Vector2(12f, -3f), 1f, true);

            public FlightInputFrame Read() => new FlightInputFrame(1f, 1f, 1f, 1f, true, true, true, true, true, 3, true);
            SessionInputFrame ISessionInput.Read() => Session;
            CameraInputFrame ICameraInput.Read() => Camera;
            PlanningInputFrame IPlanningInput.Read() => new PlanningInputFrame(true, true, true, 63, 63, true, true, true, true, true, true, true, true, true);
        }
    }
}
