using NUnit.Framework;
using Spatium.Core.Bodies;
using Spatium.Core.Flight;
using Spatium.Core.Mission;
using Spatium.Core.Terrain;

namespace Spatium.Tests.EditMode.Core.Mission
{
    /// <summary>
    /// The mission summary's rules (UX return-and-entry §10.4; UX gate B9, S13): each leg's PLANNED is its own (a node's Δv, or the
    /// program's prediction as <c>est.</c>), a leg with nothing planned and nothing flown is left out, the circularisation after a lunar
    /// ascent is its own leg (its node never the ascent's plan), and the ending comes from one table.
    /// </summary>
    public sealed class MissionSummaryRulesTests
    {
        const double MoonDistance = 384.4e6;

        static BurnFacts AboutMoon(FlightProgramId program, bool bound) => new BurnFacts(true, program, bound, bound ? 1.84e6 : double.PositiveInfinity, double.PositiveInfinity);

        [Test]
        public void The_lunar_ascent_is_the_ascent_programs_burn_and_a_node_after_it_is_the_circularisation()
        {
            var rules = new MissionLegRules();
            Assert.That(rules.Classify(MissionProgress.MoonSurface, AboutMoon(FlightProgramId.SurfaceAscent, true), out MissionProgress next), Is.EqualTo("lunar_ascent"));
            Assert.That(next, Is.EqualTo(MissionProgress.MoonAscent));
            Assert.That(rules.Classify(next, AboutMoon(FlightProgramId.Execute, true), out next), Is.EqualTo("circularise"), "the node at Ap is not the ascent");
            Assert.That(rules.Classify(next, AboutMoon(FlightProgramId.Execute, false), out next), Is.EqualTo("tei"));
            Assert.That(next, Is.EqualTo(MissionProgress.Return));
        }

        [Test]
        public void A_mission_first_seen_in_flight_starts_where_its_path_is()
        {
            var rules = new MissionLegRules();
            Assert.That(rules.StartInFlight(new BurnFacts(false, FlightProgramId.None, true, 6.5e6, MoonDistance)), Is.EqualTo(MissionProgress.ParkingOrbit),
                "a capsule placed at Earth's interface (bound, low apoapsis)");
            Assert.That(rules.StartInFlight(new BurnFacts(false, FlightProgramId.None, true, 380e6, MoonDistance)), Is.EqualTo(MissionProgress.Return));
            Assert.That(rules.StartInFlight(AboutMoon(FlightProgramId.None, true)), Is.EqualTo(MissionProgress.MoonOrbit));
        }

        [Test]
        public void Each_row_carries_its_own_plan_and_a_leg_with_nothing_planned_or_flown_is_omitted()
        {
            var record = new MissionRecord();
            Leg(record, "ascent", 0, 8926, 8924, "S1 BOOST", "S4 CORE");
            Leg(record, "tli", 3164, 0, 3230, "S7 TLI");
            Leg(record, "lunar_ascent", 0, 1890, 1834, "S11 RETURN");
            Leg(record, "circularise", 19, 0, 19, "S11 RETURN");
            Leg(record, "mcc_return", 0, 0, 0.0);
            Leg(record, "deorbit", 0, 0, 21);

            var rows = new MissionSummaryRow[8];
            int count = new MissionSummaryRules().Rows(record, rows);
            Assert.That(count, Is.EqualTo(5), "the empty return correction is left out");
            Assert.That(rows[0].Kind, Is.EqualTo(PlannedKind.Estimate));
            Assert.That(rows[0].Planned, Is.EqualTo(8926));
            Assert.That(rows[0].Difference, Is.EqualTo(-2));
            Assert.That(rows[1].Kind, Is.EqualTo(PlannedKind.Node));
            Assert.That(rows[1].Planned, Is.EqualTo(3164));
            Assert.That(rows[2].LegId, Is.EqualTo("lunar_ascent"));
            Assert.That(rows[2].Planned, Is.EqualTo(1890), "the ascent's own prediction, never the circularisation's 19 m/s node");
            Assert.That(rows[3].Planned, Is.EqualTo(19));
            Assert.That(rows[4].LegId, Is.EqualTo("deorbit"));
            Assert.That(rows[4].Kind, Is.EqualTo(PlannedKind.None), "flown by hand: nothing planned");
            Assert.That(rows[4].Planned, Is.NaN, "never 0 for a missing number");
            Assert.That(rows[0].Stages, Is.EqualTo(new[] { "S1 BOOST", "S4 CORE" }));

            MissionSummaryTotals totals = new MissionSummaryRules().Totals(record);
            Assert.That(totals.Used, Is.EqualTo(8924 + 3230 + 1834 + 19 + 21));
            Assert.That(totals.Planned, Is.EqualTo(8926 + 3164 + 1890 + 19));
            Assert.That(totals.Estimated, Is.True);
        }

        [Test]
        public void The_ending_comes_from_one_table_loss_first_then_the_crew_limit_then_sea_or_land()
        {
            var rules = new MissionSummaryRules();
            var record = new MissionRecord();
            Assert.That(rules.Ending(record, 0), Is.EqualTo(MissionEnding.InFlight));

            record.Events.Add(Down(SurfaceKind.Water));
            Assert.That(rules.Ending(record, 0), Is.EqualTo(MissionEnding.CompleteAtSea));
            Assert.That(rules.Ending(record, 1), Is.EqualTo(MissionEnding.EndedCrewLimit));

            var land = new MissionRecord();
            land.Events.Add(Down(SurfaceKind.Land));
            Assert.That(rules.Ending(land, 0), Is.EqualTo(MissionEnding.CompleteOnLand));

            var lost = new MissionRecord();
            lost.Events.Add(new MissionEvent(MissionEventKind.VehicleLost, 10, BodyId.None, null, double.NaN, double.NaN, double.NaN, 0, 0, SurfaceKind.Land));
            Assert.That(rules.Ending(lost, 1), Is.EqualTo(MissionEnding.EndedVehicleLost));
        }

        static MissionEvent Down(SurfaceKind surface) =>
            new MissionEvent(MissionEventKind.Splashdown, 100, BodyId.None, null, 8.6, 70, 3.7e6, 0, 0, surface);

        static void Leg(MissionRecord record, string id, double planned, double estimated, double used, params string[] stages)
        {
            MissionLegTotal leg = record.Leg(id);
            leg.Planned = planned;
            leg.Estimated = estimated;
            leg.Used = used;
            leg.Burns = 1;
            leg.Stages.AddRange(stages);
        }
    }
}
