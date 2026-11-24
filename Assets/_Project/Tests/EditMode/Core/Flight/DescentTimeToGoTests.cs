using NUnit.Framework;
using Spatium.Core.Contact;
using Spatium.Core.Flight;

namespace Spatium.Tests.EditMode.Core.Flight
{
    /// <summary>
    /// UX gate S6 re-run C2 (d) and N4: DESCENT's time to touchdown is its guidance's (APPROACH t_go to the low gate plus TERMINAL's law from the
    /// gate's 60 m: 45 m at 1.5 m/s and 15 m at 1.0 m/s = 45 s), none in BRAKING; TTI shows only coasting down.
    /// </summary>
    public sealed class DescentTimeToGoTests
    {
        static readonly DescentSettings Settings = DescentSettings.Default;

        static ProgramStatus Status(ProgramPhase phase, ProgramStatusKind kind, double value1, double value2, double value3) =>
            ProgramStatus.Running(FlightProgramId.Descent, ProgramState.Active, phase, kind, value1, value2, value3, -1);

        [Test]
        public void TouchdownIsTheGuidanceTimeToGoPlusTheTerminalLaw()
        {
            Assert.That(DescentTimeToGo.Terminal(60.0, Settings.Terminal), Is.EqualTo(45.0 / 1.5 + 15.0 / 1.0).Within(1e-12));
            Assert.That(DescentTimeToGo.Terminal(10.0, Settings.Terminal), Is.EqualTo(10.0).Within(1e-12), "below the switch: 1.0 m/s");

            // RT 16c: APPROACH, gate in 2m 00s — touchdown est. 2m 45s (flown: 2m 43s), not 2 087 m / 31.3 m/s = 1m 06s.
            ProgramStatus approach = Status(ProgramPhase.DescentApproach, ProgramStatusKind.SiteAhead, 4588.0, 120.0, 497.0);
            Assert.That(DescentTimeToGo.Touchdown(in approach, Settings), Is.EqualTo(165.0).Within(1e-9));

            ProgramStatus terminal = Status(ProgramPhase.DescentTerminal, ProgramStatusKind.RateOfDescent, -1.5, 40.0, double.NaN);
            Assert.That(DescentTimeToGo.Touchdown(in terminal, Settings), Is.EqualTo(25.0 / 1.5 + 15.0).Within(1e-9));

            ProgramStatus braking = Status(ProgramPhase.DescentBraking, ProgramStatusKind.BrakingMargin, 760.0, 0.9, 139.6e3);
            Assert.That(double.IsNaN(DescentTimeToGo.Touchdown(in braking, Settings)), Is.True, "BRAKING: no time");
        }

        [Test]
        public void TimeToImpactShowsOnlyCoastingDown()
        {
            // Ballistic from 60 m at −2.6 m/s on the Moon (1.62 m/s²): (−2.6 + √(2.6² + 2·1.62·60)) / 1.62 = 7.08 s — shown only engine off.
            double tti = (-2.6 + System.Math.Sqrt(2.6 * 2.6 + 2 * 1.62 * 60)) / 1.62;
            Assert.That(SurfaceReadout.ShownTimeToImpact(tti, false, -2.6), Is.EqualTo(tti));
            Assert.That(double.IsNaN(SurfaceReadout.ShownTimeToImpact(tti, true, -2.6)), Is.True, "RT 17: engine firing");
            Assert.That(double.IsNaN(SurfaceReadout.ShownTimeToImpact(122.0, false, 12.0)), Is.True, "RT 24: climbing");
        }
    }
}
