using NUnit.Framework;
using Spatium.Core.Simulation;
using Spatium.Gameplay.Session;
using Spatium.Tests.EditMode.Gameplay.Support;

namespace Spatium.Tests.EditMode.Gameplay.Session
{
    /// <summary>Warp keys while paused (UX spec §4/§2.6): they step the remembered rate, and the clock stays paused until un-paused.</summary>
    public sealed class WarpPresenterTests
    {
        // Ladder 1, 2, 4 | 10, 100.
        static readonly SimulationSettings Settings = new SimulationSettings(0.02, 12, new[] { 1.0, 2.0, 4.0 }, new[] { 10.0, 100.0 });

        ImmediateClock _clock;
        KeyedSessionInput _input;
        WarpPresenter _warp;

        [SetUp]
        public void SetUp()
        {
            _clock = new ImmediateClock();
            _input = new KeyedSessionInput();
            _warp = new WarpPresenter(_input, _clock, Settings);
        }

        void Press(bool warpUp = false, bool warpDown = false, bool pause = false)
        {
            _input.Frame = KeyedSessionInput.Keys(warpUp, warpDown, pause);
            _warp.Present(1f / 60f);
        }

        [Test]
        public void Warp_up_while_paused_steps_the_remembered_rate_and_stays_paused()
        {
            Press(warpUp: true);
            Press(warpUp: true);
            Assert.That(_clock.RequestedWarpRate, Is.EqualTo(4.0));

            Press(pause: true);
            Assert.That(_clock.RequestedWarpRate, Is.EqualTo(0.0));

            Press(warpUp: true);
            Assert.That(_clock.RequestedWarpRate, Is.EqualTo(0.0), "still paused");

            Press(pause: true);
            Assert.That(_clock.RequestedWarpRate, Is.EqualTo(10.0), "un-paused one rung above the paused rate (4 → 10)");
        }

        [Test]
        public void Warp_down_while_paused_steps_down_and_never_unpauses()
        {
            Press(warpUp: true);
            Press(pause: true);
            Press(warpDown: true);
            Press(warpDown: true);
            Assert.That(_clock.RequestedWarpRate, Is.EqualTo(0.0), "still paused at the bottom rung");

            Press(pause: true);
            Assert.That(_clock.RequestedWarpRate, Is.EqualTo(1.0), "2 → 1 → clamped at 1");
        }
    }
}
