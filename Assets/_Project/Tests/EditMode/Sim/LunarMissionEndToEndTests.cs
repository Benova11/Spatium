using System.Diagnostics;
using System.Text;
using NUnit.Framework;
using Spatium.Core.Contact;
using Spatium.Core.Flight;
using Spatium.Core.Math;
using Spatium.Core.Vehicles;
using Spatium.Tests.EditMode.Core;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Sim
{
    /// <summary>
    /// The reference mission in one continuous run (Sprint 4 T8; category LongRun): the stock LV-9 on the Cape pad at the game's
    /// start to standing on the Moon at SW Mare Tranquillitatis — every leg flown by the game's programs on the vehicle the previous
    /// leg left (<see cref="LunarMission"/>), flown twice for determinism.
    /// <para>Acceptance at each seam, against the spec's numbers: the launch window's plane holds the Moon at the arrival
    /// (<see cref="Spatium.Core.Planning.ILaunchWindowCalculator"/>'s rule); ascent to 200 ± 5 km at i = 28.5 ± 0.05° on the second stage
    /// with Δv expended 8.95–9.10 km/s (brief §A) and the third stage full; TLI on the free return 3,159 ± 15 m/s (brief §C, non-planar),
    /// flown with the fixed-vector loss of the brief (≤ the 3,240 budget line: planned + predicted loss + 10), EXEC's remaining ≤ 0.02 m/s, the
    /// pilot staging only where EXEC waits; MCC ≤ 30 m/s (RM row 3) leaving periselene 100–120 km on a free return; the SOI change at
    /// the predicted instant; LOI ≤ 940 m/s (RM row 4) into 100–130 km; the deorbit within 1 m/s of the Hohmann value for the orbit
    /// flown; DESCENT lands inside <see cref="TouchdownLimits"/> within 100 m of the site with ≤ 2,100 m/s from PDI and the Sun
    /// 7–15° up; no structural break, no stage fired but the four the pilot pressed, warp within its limits; a bit-identical second run.
    /// The report gives each leg's Δv planned and used, the propellant per stage, and what the return stage keeps for M5.</para>
    /// </summary>
    [Category("LongRun")]
    public sealed class LunarMissionEndToEndTests
    {
        const double Degree = MathD.DegreesToRadians;

        /// <summary>M5's legs on the return stage (the budget lines, <c>MissionTargetCatalog</c>; M5 brief §J): lunar ascent 1,850, TEI 950, return corrections 30 m/s.</summary>
        const double LunarAscent = 1850.0, Tei = 950.0, ReturnCorrections = 30.0;

        /// <summary>The 10 % propellant reserve every in-space stage carries over its listed Δv (RM §2.2).</summary>
        const double Reserve = 0.10;

        [SetUp]
        public void OnlyWhenRequested() => LongRunGate.RequireRequest();

        [Test]
        public void The_reference_mission_flies_from_the_Cape_pad_to_the_Tranquillitatis_site_in_one_run()
        {
            var watch = Stopwatch.StartNew();
            var mission = new LunarMission();
            try
            {
                mission.Fly();
            }
            finally
            {
                TestContext.WriteLine($"{(mission.Lola ? "LOLA" : "spherical (LOLA grids absent)")} Moon; first run {watch.Elapsed.TotalSeconds:F1} s wall");
                TestContext.WriteLine(mission.Log.ToString());
                TestContext.WriteLine(Report(mission));
            }

            AssertSeams(mission);

            var again = new LunarMission();
            again.Fly();
            TestContext.WriteLine($"both runs {watch.Elapsed.TotalSeconds:F1} s wall");
            Assert.That(again.Legs.Count, Is.EqualTo(mission.Legs.Count));
            for (int i = 0; i < mission.Legs.Count; i++)
            {
                Assert.That(again.Legs[i].Hash, Is.EqualTo(mission.Legs[i].Hash), $"determinism: the universe after '{mission.Legs[i].Name}' bit-identical on a second run");
            }
        }

        static void AssertSeams(LunarMission m)
        {
            Assert.That(m.Legs.Count, Is.EqualTo(10), "every leg flown: " + m.Legs[m.Legs.Count - 1].Name + " — " + m.Legs[m.Legs.Count - 1].Outcome);

            LunarMissionLeg ascent = m.Leg("ascent"), tli = m.Leg("TLI"), mcc = m.Leg("MCC"), loi = m.Leg("LOI"), deorbit = m.Leg("deorbit"), descent = m.Leg("descent");
            // Launch window (the Core rule) and the ascent (brief §A).
            Assert.That(System.Math.Abs(m.LiftOff - m.Window.LaunchTime), Is.LessThan(0.1), "lift-off in the window");
            Assert.That(System.Math.Abs(m.MoonOutOfPlane), Is.LessThan(0.5 * Degree), "the parking plane holds the Moon at the arrival (B-plane miss ≲ 3,000 km)");
            Assert.That(ascent.Periapsis, Is.EqualTo(200e3).Within(5e3));
            Assert.That(ascent.Apoapsis, Is.EqualTo(200e3).Within(5e3));
            Assert.That(ascent.Used, Is.InRange(8950.0, 9100.0), "Δv expended (brief §A)");
            Assert.That(ascent.ThirdStage, Is.EqualTo(m.ThirdStageLoaded).Within(1.0), "the third stage untouched in the parking orbit");
            Assert.That(m.Ascent.Structure.MaxUtilisation, Is.LessThan(1.0), "no joint failed in the ascent");

            // TLI (brief §B/§C).
            Assert.That(tli.Planned, Is.EqualTo(3158.7).Within(15.0), "the free return's Δv (brief §C: 3,159 ± 15 non-planar)");
            Assert.That(tli.Used, Is.LessThanOrEqualTo(3240.0), "TLI within its budget line (3,240 = planned + the predicted finite-burn loss + 10)");
            Assert.That(System.Math.Abs(tli.Residual), Is.LessThanOrEqualTo(0.02), "EXEC's remaining at cut-off (energy measure)");
            Assert.That(m.PlannedArrival.Periselene, Is.EqualTo(110e3).Within(10e3));
            Assert.That(System.Math.Abs(m.TliIgnitionLate), Is.LessThanOrEqualTo(0.02 + 1e-9), "ignition at t_n − t½ to one step");

            // MCC (RM row 3) and the coast.
            Assert.That(mcc.Used, Is.LessThanOrEqualTo(30.0), "MCC within its budget");
            Assert.That(m.Corrected.Periselene, Is.InRange(100e3, 120e3), "periselene restored to 100–120 km");
            Assert.That(m.Corrected.FreeReturn, Is.True, "still a free return after the MCC");
            Assert.That(System.Math.Abs(m.SoiChangeMiss), Is.LessThan(1e-3), "warp to the next event stops at the SOI change, at the predicted instant");

            // LOI (RM row 4) and lunar orbit.
            Assert.That(loi.Used, Is.LessThanOrEqualTo(940.0), "LOI within its budget line");
            Assert.That(loi.Periapsis, Is.InRange(100e3, 130e3));
            Assert.That(loi.Apoapsis, Is.InRange(100e3, 130e3));
            Assert.That(m.LandingPass.Sun, Is.InRange(7 * Degree, 15 * Degree));
            Assert.That(System.Math.Abs(m.LandingCrossrange), Is.LessThan(2000.0), "the MCC laid the plane over the site: no plane change");

            // Deorbit: the Hohmann value from the orbit flown to 15 km (vis-viva at the deorbit radius).
            double r1 = TestBodies.MoonRadius + 0.5 * (loi.Periapsis + loi.Apoapsis), r2 = TestBodies.MoonRadius + 15e3, mu = TestBodies.MoonMu;
            double hohmann = System.Math.Sqrt(mu / r1) - System.Math.Sqrt(mu * (2 / r1 - 2 / (r1 + r2)));
            Assert.That(deorbit.Used, Is.EqualTo(hohmann).Within(1.0), "deorbit = Hohmann for the orbit flown");
            Assert.That(deorbit.Periapsis, Is.EqualTo(15e3).Within(1e3));

            // Descent and touchdown (brief §D).
            Assert.That(m.FinalOutcome, Is.EqualTo(ProgramOutcome.Landed));
            Assert.That(m.Touchdown, Is.Not.Null);
            Assert.That(m.Touchdown.Outcome, Is.EqualTo(TouchdownOutcome.Landed));
            Assert.That(m.Touchdown.SinkRate, Is.LessThanOrEqualTo(TouchdownLimits.Default.MaxSinkRate));
            Assert.That(m.Touchdown.HorizontalSpeed, Is.LessThanOrEqualTo(0.3));
            Assert.That(m.DistanceFromSite, Is.LessThanOrEqualTo(100.0));
            Assert.That(descent.Used, Is.LessThanOrEqualTo(2100.0), "Δv from PDI (brief 2,000 ± 5 %)");
            Assert.That(m.SunAtTouchdown, Is.InRange(7 * Degree, 15 * Degree));
            Assert.That(descent.Descent, Is.GreaterThan(0.0), "propellant left in the descent stage");
            Assert.That(descent.Return, Is.EqualTo(m.ReturnLoaded).Within(1.0), "the return stage untouched");
            Assert.That(m.TerrainCommitted, Is.LessThan(deorbit.Start), "the Moon's ground committed before the descent orbit");

            // Whole-run seams.
            Assert.That(m.Sim.Events.Broken.FindAll(b => b.Vehicle == m.Vehicle.Id), Is.Empty, "no structural break on the vehicle");
            Assert.That(m.StagePresses, Is.EqualTo(3), "staged only where the pilot pressed: one STAGE prompt in TLI (the staging pair), the S3 disposal and the descent engine");
            Assert.That(m.Vehicle.CurrentStage, Is.EqualTo(TestLv9.AscentStageLimit + 3), "no unplanned staging");
            Assert.That(m.WarpViolations, Is.Zero, "off rails only at physics warp");
        }

        /// <summary>The mission report: per leg the budget line, Δv planned and used, the margin, the propellant per stage and the mission time.</summary>
        static string Report(LunarMission m)
        {
            var text = new StringBuilder();
            text.AppendLine("| Leg | Stage | Budget m/s | Planned m/s | Used m/s | Margin m/s | S3 t | D t | R t | MET at end |");
            text.AppendLine("|---|---|---|---|---|---|---|---|---|---|");
            foreach (LunarMissionLeg leg in m.Legs)
            {
                text.AppendLine($"| {leg.Name} | {leg.Stage} | {Num(leg.Budget, "F0")} | {Num(leg.Planned, "F1")} | {Num(leg.Used, "F1")} | {Num(leg.Budget - leg.Used, "F0")} | " +
                                $"{Num(leg.ThirdStage / 1000, "F2")} | {Num(leg.Descent / 1000, "F2")} | {Num(leg.Return / 1000, "F2")} | {m.Elapsed(leg.End)} |");
            }

            double ve = TestLv9.LanderIspVac * PhysicalConstants.StandardGravity, m5 = LunarAscent + Tei + ReturnCorrections;
            double needed = m.ReturnStackMass * (1 - System.Math.Exp(-m5 / ve));
            text.AppendLine($"descent stage: {m.DescentLoaded / 1000:F2} t loaded, {m.Leg("descent")?.Descent / 1000:F2} t left at touchdown " +
                            $"(RM §2.3: 3.89 t reserve); third stage dropped with {m.Leg("TLI")?.ThirdStage / 1000:F2} t");
            text.AppendLine($"return stage + capsule on the Moon: {m.ReturnStackMass / 1000:F2} t, {m.ReturnLoaded / 1000:F2} t propellant, Δv {m.ReturnStageDeltaV:F0} m/s; " +
                            $"M5 needs {m5:F0} m/s (ascent {LunarAscent:F0} + TEI {Tei:F0} + MCC {ReturnCorrections:F0}) = {needed / 1000:F2} t, {(1 + Reserve) * needed / 1000:F2} t with " +
                            $"the 10 % reserve → margin {(m.ReturnLoaded - (1 + Reserve) * needed) / 1000:+0.00;−0.00} t, {m.ReturnStageDeltaV - m5:+0;−0} m/s");
            text.AppendLine($"launch window: lift-off {(m.Window.LaunchTime - LunarMission.GameStart) / 86400:F3} d after the game's start; Moon δ {m.Window.TargetDeclination / Degree:F2}°, " +
                            $"{m.MoonOutOfPlane / Degree:F2}° out of the parking plane at the arrival; landing pass {m.OrbitsWaited} orbits after LOI, crossrange " +
                            $"{m.LandingCrossrange / 1000:F2} km, plane change {m.PlaneChange:F1} m/s; TLI ORIENT {m.OrientTime:F0} s; capped frames {m.CappedFrames}");
            return text.ToString();
        }

        static string Num(double value, string format) => double.IsNaN(value) ? "—" : value.ToString(format, System.Globalization.CultureInfo.InvariantCulture);
    }
}
