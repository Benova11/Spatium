using NUnit.Framework;
using Spatium.Gameplay.Hud;

namespace Spatium.Tests.EditMode.Gameplay.Hud
{
    /// <summary>
    /// UX gate S3 (<see cref="PassPeak"/>): the launch's peak (4.0 g, 29.6 kPa) never shows in the entry — the peak starts again when the
    /// vehicle comes down through the boundary, reads the sampled maximum until the entry beats the launch, then Core's (exact) peak.
    /// </summary>
    public sealed class PassPeakTests
    {
        [Test]
        public void The_launch_peak_does_not_carry_into_the_entry_and_the_entry_peak_is_cores_once_it_is_set_inside_the_pass()
        {
            var peak = new PassPeak();
            // Launch: Core's flight peak 4.0 set at t = 150 s, inside the launch pass.
            peak.Update(false, 3.0, 4.0, 150, 160);
            Assert.That(peak.Peak, Is.EqualTo(4.0));
            Assert.That(peak.Entering, Is.False, "the launch's pass is not an entry");

            // Above the boundary: no pass, no peak.
            peak.Update(true, 0.0, 4.0, 150, 1000);
            Assert.That(peak.Peak, Is.NaN);

            // Entry interface crossed at t = 2000; 1.5 now, Core's flight peak still the launch's 4.0 (set before the pass).
            peak.Update(false, 1.5, 4.0, 150, 2000);
            Assert.That(peak.Entering, Is.True);
            Assert.That(peak.Peak, Is.EqualTo(1.5), "the launch's 4.0 is not this pass's");
            peak.Update(false, 3.2, 4.0, 150, 2010);
            peak.Update(false, 2.9, 4.0, 150, 2011);
            Assert.That(peak.Peak, Is.EqualTo(3.2), "the sampled maximum of the pass");

            // The entry beats the launch: Core's new peak (7.4, set at 2050, between frames) is exact.
            peak.Update(false, 7.1, 7.4, 2050, 2051);
            Assert.That(peak.Peak, Is.EqualTo(7.4));
        }

        [Test]
        public void Reset_forgets_the_flight()
        {
            var peak = new PassPeak();
            peak.Update(true, 0, 0, double.NegativeInfinity, 0);
            peak.Update(false, 5, 5, 10, 10);
            peak.Reset();
            Assert.That(peak.Entering, Is.False);
            peak.Update(false, 2, 9, 1, 20);
            Assert.That(peak.Peak, Is.EqualTo(9), "a new flight from its start takes Core's flight peak");
        }
    }
}
