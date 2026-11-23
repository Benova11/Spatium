using NUnit.Framework;
using Spatium.Core.Bodies;
using Spatium.Core.Flight;
using Spatium.Core.LifeSupport;
using Spatium.Core.Math;
using Spatium.Core.Power;
using Spatium.Core.Vehicles;
using Spatium.Core.VehicleSystems;
using Spatium.Gameplay.Hud;

namespace Spatium.Tests.EditMode.Gameplay.Hud
{
    /// <summary>
    /// The SYSTEMS block's one threshold table (UX living-vehicle §2.4, §5, §7) against the M6 brief's stated numbers in Core's defaults: leads
    /// 24 h (caution) and 1 h (warning); CO₂ 1 / 2 kPa; cabin O₂ 15 kPa; RCS 25 % / 10 %; AUTO dead-bands 2° coasting, 0.5° pointing.
    /// </summary>
    public sealed class SystemsLevelRulesTests
    {
        static readonly SystemsLevelRules Rules = new SystemsLevelRules(SystemsForecastSettings.Default, LifeSupportSettings.Default,
            AttitudePropellantSettings.Default, PowerSettings.Default);

        static PowerReadout Power(bool busUp, double emptyIn, bool ground = false) =>
            new PowerReadout(0.5, 0, 1, busUp, ground, 0, 1000, emptyIn, double.NaN, 0.5, false, BodyId.None, double.NaN, double.NaN, null,
                PowerShortfall.None, 0.10, 0.20, false);

        static LifeSupportReadout Life(double co2, double o2, bool removal = true) =>
            new LifeSupportReadout(2, CrewCondition.Nominal, CrewLossCause.None, new PoolReadout[0], o2, co2, removal, default, double.PositiveInfinity, co2);

        [Test]
        public void BatteryEmptyIsGradedByTheLeads()
        {
            Assert.That(Rules.Power(Power(true, 25 * 3600.0)), Is.EqualTo(ReadoutLevel.None), "beyond 24 h");
            Assert.That(Rules.Power(Power(true, 3 * 3600.0 + 40 * 60)), Is.EqualTo(ReadoutLevel.Caution), "3h 40m: inside 24 h");
            Assert.That(Rules.Power(Power(true, 52 * 60.0)), Is.EqualTo(ReadoutLevel.Warning), "52m: inside 1 h");
            Assert.That(Rules.Power(Power(true, double.NaN)), Is.EqualTo(ReadoutLevel.None), "not within the horizon");
            Assert.That(Rules.Power(Power(false, double.NaN)), Is.EqualTo(ReadoutLevel.Warning), "bus dead");
            Assert.That(Rules.Power(Power(false, double.NaN, true)), Is.EqualTo(ReadoutLevel.None), "ground power");
        }

        [Test]
        public void CabinFollowsTheCarbonDioxideAndOxygenLevels()
        {
            Assert.That(Rules.Cabin(Life(400, 21000)), Is.EqualTo(ReadoutLevel.None), "nominal 0.4 / 21 kPa");
            Assert.That(Rules.Cabin(Life(1000, 21000)), Is.EqualTo(ReadoutLevel.Caution), "CO2 1.0 kPa: symptoms");
            Assert.That(Rules.Cabin(Life(2000, 21000)), Is.EqualTo(ReadoutLevel.Warning), "CO2 2.0 kPa: impaired");
            Assert.That(Rules.Cabin(Life(400, 15000)), Is.EqualTo(ReadoutLevel.Warning), "O2 15 kPa: impaired");
            Assert.That(Rules.Cabin(Life(400, 21000, false)), Is.EqualTo(ReadoutLevel.Caution), "removal stopped");
        }

        [Test]
        public void RcsHostIsGradedAtItsFractions()
        {
            Assert.That(Rules.Rcs(new RcsHostReadout(1, 120, 400, false, true)), Is.EqualTo(ReadoutLevel.None), "30 %");
            Assert.That(Rules.Rcs(new RcsHostReadout(1, 100, 400, false, true)), Is.EqualTo(ReadoutLevel.Caution), "25 %");
            Assert.That(Rules.Rcs(new RcsHostReadout(1, 40, 400, false, true)), Is.EqualTo(ReadoutLevel.Warning), "10 %");
            Assert.That(Rules.Rcs(new RcsHostReadout(1, 0, 400, false, true)), Is.EqualTo(ReadoutLevel.Warning), "empty");
        }

        [Test]
        public void DeadBandClassNamesTightAndWide()
        {
            Assert.That(Rules.DeadBandClass(Rcs(0.1, false)), Is.EqualTo(-1), "0.1 deg TIGHT");
            Assert.That(Rules.DeadBandClass(Rcs(0.5, false)), Is.EqualTo(0), "0.5 deg");
            Assert.That(Rules.DeadBandClass(Rcs(5.0, false)), Is.EqualTo(1), "5.0 deg WIDE");
            Assert.That(Rules.DeadBandClass(Rcs(2.0, true)), Is.EqualTo(0), "AUTO");
        }

        [Test]
        public void WarpStopLevelsFollowTheLeadAndTheKind()
        {
            var day = new VehicleSystemEvent(0, default, VehicleSystemEventKind.ConsequenceAhead, 86400.0, subject: VehicleSystemEventKind.BusDead);
            var hour = new VehicleSystemEvent(0, default, VehicleSystemEventKind.ConsequenceAhead, 3600.0, subject: VehicleSystemEventKind.BusDead);
            Assert.That(SystemsStopLevels.Of(day, Rules), Is.EqualTo(AlertLevel.Caution));
            Assert.That(SystemsStopLevels.Of(hour, Rules), Is.EqualTo(AlertLevel.Warning));
            Assert.That(SystemsStopLevels.Of(new VehicleSystemEvent(0, default, VehicleSystemEventKind.CarbonDioxideLevel, 1000), Rules), Is.EqualTo(AlertLevel.Caution));
            Assert.That(SystemsStopLevels.Of(new VehicleSystemEvent(0, default, VehicleSystemEventKind.CarbonDioxideLevel, 4000), Rules), Is.EqualTo(AlertLevel.Warning));
            Assert.That(SystemsStopLevels.Of(new VehicleSystemEvent(0, default, VehicleSystemEventKind.RcsLow, 0.25), Rules), Is.EqualTo(AlertLevel.Caution));
            Assert.That(SystemsStopLevels.Of(new VehicleSystemEvent(0, default, VehicleSystemEventKind.RcsLow, 0.10), Rules), Is.EqualTo(AlertLevel.Warning));
        }

        static AttitudePropellantReadout Rcs(double degrees, bool automatic) =>
            new AttitudePropellantReadout(new RcsHostReadout[0], 0, degrees * MathD.DegreesToRadians, automatic, false);
    }
}
