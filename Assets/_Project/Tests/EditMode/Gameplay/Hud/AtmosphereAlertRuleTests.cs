using NUnit.Framework;
using Spatium.Gameplay.Hud;

namespace Spatium.Tests.EditMode.Gameplay.Hud
{
    /// <summary>The air's alert rules (UX spec §2.5, §2.7): max-Q passed with 5 % hysteresis, and the q·α caution threshold.</summary>
    public sealed class AtmosphereAlertRuleTests
    {
        const double Drop = 0.05, MinimumPeak = 5000, Deg = System.Math.PI / 180.0;

        [Test]
        public void Max_q_passes_once_q_has_fallen_5_percent_below_the_peak()
        {
            var marker = new MaxDynamicPressureMarker();
            Assert.That(marker.Update(20000, 20000, Drop, MinimumPeak), Is.False, "climbing: q is the peak");
            Assert.That(marker.Update(30800, 30800, Drop, MinimumPeak), Is.False);
            Assert.That(marker.Update(29600, 30800, Drop, MinimumPeak), Is.False, "3.9 % below: a ripple in the bucket");
            Assert.That(marker.Passed, Is.False);

            Assert.That(marker.Update(29200, 30800, Drop, MinimumPeak), Is.True, "5.2 % below: passed, announced once");
            Assert.That(marker.Passed, Is.True);
            Assert.That(marker.AnnouncedPeak, Is.EqualTo(30800));
            Assert.That(marker.Update(25000, 30800, Drop, MinimumPeak), Is.False, "not announced again");
            Assert.That(marker.Passed, Is.True, "the marker stays");
        }

        [Test]
        public void A_small_peak_is_not_max_q_and_a_higher_one_rearms_the_marker()
        {
            var marker = new MaxDynamicPressureMarker();
            Assert.That(marker.Update(100, 4000, Drop, MinimumPeak), Is.False, "a hop off the pad has no max-Q");

            Assert.That(marker.Update(9000, 10000, Drop, MinimumPeak), Is.True);
            Assert.That(marker.Update(12000, 12000, Drop, MinimumPeak), Is.False, "q climbs past the announced peak (re-entry)");
            Assert.That(marker.Passed, Is.False, "re-armed");
            Assert.That(marker.Update(40000, 40000, Drop, MinimumPeak), Is.False);
            Assert.That(marker.Update(37900, 40000, Drop, MinimumPeak), Is.True, "the new peak is announced");
            Assert.That(marker.AnnouncedPeak, Is.EqualTo(40000));
        }

        [Test]
        public void Q_alpha_caution_rises_above_its_threshold_and_clears_below_90_percent_of_it()
        {
            // The spec's example: 31.2 kPa at 6.4° is 199.7 kPa·deg.
            Assert.That(AerodynamicLoadRule.QAlpha(31200, 6.4 * Deg), Is.EqualTo(199.68).Within(1e-9));
            Assert.That(AerodynamicLoadRule.QAlpha(double.NaN, 6.4 * Deg), Is.EqualTo(0), "unknown angle (low q): no load");

            const double threshold = 120, clear = 0.9;
            Assert.That(AerodynamicLoadRule.Caution(false, 120, threshold, clear), Is.False, "at the threshold: not yet");
            Assert.That(AerodynamicLoadRule.Caution(false, 121, threshold, clear), Is.True);
            Assert.That(AerodynamicLoadRule.Caution(true, 110, threshold, clear), Is.True, "holds above 108");
            Assert.That(AerodynamicLoadRule.Caution(true, 107, threshold, clear), Is.False, "clears below 108");
            Assert.That(AerodynamicLoadRule.Caution(false, 110, threshold, clear), Is.False, "the band does not raise it");
        }
    }
}
