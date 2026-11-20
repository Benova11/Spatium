using NUnit.Framework;
using Spatium.Gameplay.Hud;

namespace Spatium.Tests.EditMode.Gameplay.Hud
{
    /// <summary>The speed-frame choice (UX spec §2.2): hysteresis at the surface-frame ceiling and the manual hold. Attitude angles are Core's (OrbitReaderTests).</summary>
    public sealed class SpeedFrameSelectorTests
    {
        const double Ceiling = 100000, Hysteresis = 2000;

        [Test]
        public void Speed_frame_switches_at_the_ceiling_with_hysteresis()
        {
            var frame = new SpeedFrameSelector();
            frame.Update(50000, Ceiling, Hysteresis);
            Assert.That(frame.Frame, Is.EqualTo(SpeedFrame.Surface), "starts SRF below the ceiling");

            frame.Update(100000, Ceiling, Hysteresis);
            Assert.That(frame.Frame, Is.EqualTo(SpeedFrame.Orbital), "ORB at the ceiling");
            Assert.That(frame.ChangedThisUpdate, Is.True);

            frame.Update(99000, Ceiling, Hysteresis);
            Assert.That(frame.Frame, Is.EqualTo(SpeedFrame.Orbital), "inside the 2 km band: no flicker");

            frame.Update(97900, Ceiling, Hysteresis);
            Assert.That(frame.Frame, Is.EqualTo(SpeedFrame.Surface), "back to SRF below ceiling − 2 km");
        }

        [Test]
        public void A_manual_toggle_holds_until_the_next_crossing()
        {
            var frame = new SpeedFrameSelector();
            frame.Update(50000, Ceiling, Hysteresis);
            frame.Toggle();
            Assert.That(frame.Frame, Is.EqualTo(SpeedFrame.Orbital));

            frame.Update(60000, Ceiling, Hysteresis);
            Assert.That(frame.Frame, Is.EqualTo(SpeedFrame.Orbital), "held while no crossing happens");

            frame.Update(101000, Ceiling, Hysteresis);
            frame.Toggle();
            Assert.That(frame.Frame, Is.EqualTo(SpeedFrame.Surface), "toggled again above the ceiling");
            frame.Update(97000, Ceiling, Hysteresis);
            Assert.That(frame.Frame, Is.EqualTo(SpeedFrame.Surface), "the downward crossing hands back to automatic (SRF)");
            frame.Update(101000, Ceiling, Hysteresis);
            Assert.That(frame.Frame, Is.EqualTo(SpeedFrame.Orbital), "and the next upward crossing switches as usual");
        }
    }
}
