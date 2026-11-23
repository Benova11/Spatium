using NUnit.Framework;
using Spatium.Core.Contact;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Hud;
using Spatium.Gameplay.Planning;

namespace Spatium.Tests.EditMode.Gameplay.Hud
{
    /// <summary>
    /// The landing HUD's rules (planning UX §7.2, §7.6, §4.2): the surface column only on an airless body below its ceiling (or under
    /// DESCENT), STOP hidden while Core reports it not applicable, its grades, the burn line's Δv (planned until ignition, to go while
    /// burning) and the touchdown message's cause and limit, from the report and Core's limits.
    /// </summary>
    public sealed class LandingRulesTests
    {
        const double MoonCeiling = 15_000.0;
        const double Deg = System.Math.PI / 180.0;

        [Test]
        public void Surface_column_shows_only_on_an_airless_body_below_its_ceiling_or_under_descent()
        {
            Assert.That(SurfaceColumnRules.ShowsColumn(0.0, 14_000.0, MoonCeiling, false), Is.True, "Moon, below 15 km");
            Assert.That(SurfaceColumnRules.ShowsColumn(0.0, 16_000.0, MoonCeiling, false), Is.False, "Moon, above the ceiling");
            Assert.That(SurfaceColumnRules.ShowsColumn(0.0, 16_000.0, MoonCeiling, true), Is.True, "DESCENT engaged above the ceiling");
            Assert.That(SurfaceColumnRules.ShowsColumn(100_000.0, 1_000.0, 100_000.0, true), Is.False, "Earth: an atmosphere, never");
        }

        [Test]
        public void Stop_gauge_hides_while_not_applicable_and_grades_against_radar_altitude()
        {
            Assert.That(SurfaceColumnRules.StopShown(double.NaN, -20.0, true), Is.False, "braking: horizontal speed above vertical");
            Assert.That(SurfaceColumnRules.StopShown(342.0, -20.0, false), Is.True, "sinking by hand");
            Assert.That(SurfaceColumnRules.StopShown(double.PositiveInfinity, 0.5, true), Is.True, "cannot stop under DESCENT: shown, full gauge");
            Assert.That(SurfaceColumnRules.StopShown(double.PositiveInfinity, 0.2, false), Is.False, "the ascent's cut-off: climbing, nothing to stop");
            Assert.That(SurfaceColumnRules.ClearanceLevel(31.0, 0.0, 500.0, 150.0), Is.EqualTo(ReadoutLevel.None), "CLR: lifting off, the least is here");
            Assert.That(SurfaceColumnRules.ClearanceLevel(120.0, 14.0, 500.0, 150.0), Is.EqualTo(ReadoutLevel.Warning), "CLR: terrain ahead under 150 m");
            Assert.That(SurfaceColumnRules.ClearanceLevel(300.0, 14.0, 500.0, 150.0), Is.EqualTo(ReadoutLevel.Caution));

            Assert.That(SurfaceColumnRules.StopLevel(SurfaceColumnRules.StopFraction(342.0, 812.0), 0.7, 1.0), Is.EqualTo(ReadoutLevel.None));
            Assert.That(SurfaceColumnRules.StopLevel(SurfaceColumnRules.StopFraction(600.0, 812.0), 0.7, 1.0), Is.EqualTo(ReadoutLevel.Caution));
            Assert.That(SurfaceColumnRules.StopLevel(SurfaceColumnRules.StopFraction(812.0, 812.0), 0.7, 1.0), Is.EqualTo(ReadoutLevel.Warning));
            Assert.That(SurfaceColumnRules.IgnitionShown(14.0, 41.0, engineFiring: false), Is.True);
            Assert.That(SurfaceColumnRules.IgnitionShown(14.0, 41.0, engineFiring: true), Is.False, "IGN in only while the engine is off");
            Assert.That(SurfaceColumnRules.IgnitionShown(14.0, double.NaN, engineFiring: false), Is.False, "no impact predicted");
        }

        [Test]
        public void Radar_is_primary_and_the_cross_pointer_shows_below_their_heights()
        {
            Assert.That(SurfaceColumnRules.RadarPrimary(2_999.0, 3_000.0), Is.True);
            Assert.That(SurfaceColumnRules.RadarPrimary(3_001.0, 3_000.0), Is.False);
            Assert.That(SurfaceColumnRules.CrossPointer(499.0, 500.0), Is.True);
            Assert.That(SurfaceColumnRules.CrossPointer(501.0, 500.0), Is.False);
            Assert.That(SurfaceColumnRules.DescentRateCaution(-18.4, 120.0, 500.0, 10.0), Is.True, "18.4 m/s down from 120 m: faster than RDR/10 s");
            Assert.That(SurfaceColumnRules.DescentRateCaution(-1.0, 120.0, 500.0, 10.0), Is.False);
        }

        [Test]
        public void Burn_line_shows_the_planned_dv_until_ignition_and_the_dv_to_go_while_burning()
        {
            // TLI under EXEC's energy cut-off: Core's energy-equivalent to-go reads 3,802 before ignition against a planned 3,160.
            Assert.That(BurnDeltaVDisplay.Shown(false, 3160.0, 3802.0), Is.EqualTo(3160.0));
            Assert.That(BurnDeltaVDisplay.Shown(true, 3160.0, 1872.0), Is.EqualTo(1872.0));
        }

        [Test]
        public void Hard_landing_names_the_sink_rate_against_the_leg_limit_and_the_bottomed_leg()
        {
            TouchdownLimits limits = TouchdownLimits.Default;
            var legs = new[]
            {
                new LegTouchdown(1, 0.4, 90e3, false, false),
                new LegTouchdown(2, 0.7, 120e3, true, false),
            };
            var report = new TouchdownReport(0, 3.6, 0.3, 2 * Deg, 1 * Deg, legs, 120e3, 2 * Deg, 35 * Deg,
                TouchdownLimit.SinkRate | TouchdownLimit.LegBottomed, TouchdownOutcome.HardLanding);

            TouchdownMessage message = TouchdownMessages.Select(report, limits);

            Assert.That(message.Cause, Is.EqualTo(TouchdownLimit.SinkRate));
            Assert.That(message.Value, Is.EqualTo(3.6));
            Assert.That(message.Limit, Is.EqualTo(limits.MaxSinkRate), "the level-ground limit (slope 1° is not sloped)");
            Assert.That(message.Leg, Is.EqualTo(2));
            Assert.That(message.LegCause, Is.EqualTo(TouchdownLimit.LegBottomed));
        }

        [Test]
        public void Touchdown_on_a_slope_judges_the_sink_rate_against_the_sloped_limit_and_names_the_slope_cause()
        {
            TouchdownLimits limits = TouchdownLimits.Default;
            var sloped = new TouchdownReport(0, 2.7, 0.2, 9 * Deg, 9 * Deg, new LegTouchdown[0], 80e3, 9 * Deg, 30 * Deg,
                TouchdownLimit.SinkRate, TouchdownOutcome.HardLanding);
            Assert.That(TouchdownMessages.Select(sloped, limits).Limit, Is.EqualTo(limits.MaxSinkRateSloped));

            var steep = new TouchdownReport(0, 1.0, 0.2, 14 * Deg, 14 * Deg, new LegTouchdown[0], 60e3, 14 * Deg, 30 * Deg,
                TouchdownLimit.Slope, TouchdownOutcome.HardLanding);
            TouchdownMessage slope = TouchdownMessages.Select(steep, limits);
            Assert.That(slope.Cause, Is.EqualTo(TouchdownLimit.Slope));
            Assert.That(slope.Limit, Is.EqualTo(limits.MaxSlope));
        }

        [Test]
        public void Tip_over_names_the_settled_tilt_against_the_tip_angle()
        {
            var report = new TouchdownReport(0, 1.0, 1.2, 10 * Deg, 14 * Deg, new LegTouchdown[0], 60e3, 27 * Deg, 24 * Deg,
                TouchdownLimit.Slope, TouchdownOutcome.Tipped);

            TouchdownMessage message = TouchdownMessages.Select(report, TouchdownLimits.Default);

            Assert.That(message.Outcome, Is.EqualTo(TouchdownOutcome.Tipped));
            Assert.That(message.Value, Is.EqualTo(27 * Deg));
            Assert.That(message.Limit, Is.EqualTo(24 * Deg));
        }

        [Test]
        public void Leg_state_follows_contact_over_travel()
        {
            Assert.That(LegStateRule.Of(GearTarget.Deployed, 1.0, true, true, true), Is.EqualTo(LegState.Bottomed));
            Assert.That(LegStateRule.Of(GearTarget.Deployed, 1.0, true, true, false), Is.EqualTo(LegState.Loaded));
            Assert.That(LegStateRule.Of(GearTarget.Deployed, 1.0, true, false, false), Is.EqualTo(LegState.Down));
            Assert.That(LegStateRule.Of(GearTarget.Deployed, 0.4, false, false, false), Is.EqualTo(LegState.Deploying));
            Assert.That(LegStateRule.Of(GearTarget.Stowed, 0.4, false, false, false), Is.EqualTo(LegState.Stowing));
            Assert.That(LegStateRule.Of(GearTarget.Stowed, 0.0, false, false, false), Is.EqualTo(LegState.Stowed));
        }
    }
}
