using NUnit.Framework;
using Spatium.Core.Contact;

namespace Spatium.Tests.EditMode.Core.Contact
{
    /// <summary>
    /// The any-regime stop (<see cref="StopTrajectory"/>): in vertical flight it is the rocket equation's closed form
    /// (<see cref="StopBurn"/>: v(t) = c·ln(m₀/m) − g·t − u), with and without a spool-up; with no spool and no gravity the Δv it spends is the speed.
    /// </summary>
    public sealed class StopTrajectoryTests
    {
        const double Thrust = 150e3, MassFlow = 43.1, Mass = 30e3, MoonG = 1.62;

        [TestCase(30.0, 0.0)]
        [TestCase(120.0, 0.0)]
        [TestCase(60.0, 1.5)]
        public void A_vertical_stop_is_the_closed_form(double descent, double spool)
        {
            StopTrajectory stop = StopTrajectory.Integrate(-descent, 0.0, Thrust, MassFlow, Mass, MoonG, spool);
            var closed = new StopBurn(Thrust, MassFlow, Mass, MoonG, 0.0);
            Assert.That(stop.CanStop, Is.True);
            if (spool == 0.0)
            {
                Assert.That(stop.HeightLost, Is.EqualTo(closed.HeightLost(descent)).Within(1e-3 * closed.HeightLost(descent)));
                Assert.That(stop.Time, Is.EqualTo(closed.StopTime(descent)).Within(1e-3 * closed.StopTime(descent)));
            }
            else
            {
                // A linear spool-up: more height lost than an instant start, less than coasting the whole spool (StopBurn's allowance).
                var coastingSpool = new StopBurn(Thrust, MassFlow, Mass, MoonG, spool);
                Assert.That(stop.HeightLost, Is.InRange(closed.HeightLost(descent), coastingSpool.HeightLost(descent)));
            }
        }

        [Test]
        public void Without_gravity_or_spool_the_stop_spends_the_speed()
        {
            StopTrajectory stop = StopTrajectory.Integrate(-20.0, 50.0, Thrust, MassFlow, Mass, 0.0, 0.0);
            Assert.That(stop.CanStop, Is.True);
            Assert.That(stop.DeltaV, Is.EqualTo(System.Math.Sqrt(20.0 * 20.0 + 50.0 * 50.0)).Within(0.01));
        }
    }
}
