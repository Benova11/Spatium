using NUnit.Framework;
using Spatium.Core.Math;
using Spatium.Core.Vehicles;

namespace Spatium.Tests.EditMode.Core.Recovery
{
    /// <summary>
    /// The crew g limit (UX return-and-entry §12, §20.1): a run above the limit counts once it has lasted longer than the tolerance, and
    /// reports its peak and duration when it ends (<c>Crew limit exceeded - 14.2 g for 6s (limit 12 g)</c>); a shorter spike does not.
    /// </summary>
    public sealed class CrewLoadRuleTests
    {
        const double G0 = PhysicalConstants.StandardGravity, Dt = 0.02;
        static readonly CrewLimit Limit = new CrewLimit(12 * G0, 1.0);

        /// <summary>A 6.0 s plateau with a 14.2 g crest, then 5 g: one exceedance, 14.2 g for 6.0 s (± one step).</summary>
        [Test]
        public void A_six_second_run_over_twelve_g_is_one_exceedance_with_its_peak_and_duration()
        {
            var record = new CrewLoadRecord();
            Fly(record, 5 * G0, 2.0);
            Fly(record, 13 * G0, 3.0);
            Fly(record, 14.2 * G0, 1.0);
            Fly(record, 12.5 * G0, 2.0);
            Assert.That(record.Exceedances, Is.EqualTo(0), "not counted while the run lasts");
            Fly(record, 5 * G0, 1.0);

            Assert.That(record.Exceedances, Is.EqualTo(1));
            Assert.That(record.LastExceedancePeak / G0, Is.EqualTo(14.2).Within(1e-9));
            Assert.That(record.LastExceedanceDuration, Is.EqualTo(6.0).Within(Dt));
            Assert.That(record.OverLimitTime, Is.EqualTo(0), "the run is over");
        }

        /// <summary>A 0.5 s spike at 20 g (a canopy's snatch) inside the 1 s tolerance is not an exceedance.</summary>
        [Test]
        public void A_spike_shorter_than_the_tolerance_does_not_count()
        {
            var record = new CrewLoadRecord();
            Fly(record, 20 * G0, 0.5);
            Fly(record, 3 * G0, 1.0);
            Assert.That(record.Exceedances, Is.EqualTo(0));
        }

        static void Fly(CrewLoadRecord record, double sensed, double seconds)
        {
            int steps = (int)System.Math.Round(seconds / Dt);
            for (int i = 0; i < steps; i++)
            {
                CrewLoadRule.Step(record, sensed, Limit, Dt);
            }
        }
    }
}
