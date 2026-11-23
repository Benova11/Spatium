using System.Diagnostics;
using System.Text;
using NUnit.Framework;
using Spatium.Core.Contact;
using Spatium.Core.Flight;
using Spatium.Core.Math;
using Spatium.Core.Vehicles;
using Spatium.Core.VehicleSystems;
using Spatium.Tests.EditMode.Core;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Sim
{
    /// <summary>
    /// The reference mission in one continuous run (Sprint 4 T8, extended home in Sprint 5 T4; category LongRun): the stock LV-9 on the
    /// Cape pad at the game's start to standing on the Moon at SW Mare Tranquillitatis and back to a splashdown in the ocean — every leg
    /// flown by the game's programs on the vehicle the previous leg left (<see cref="LunarMission"/>), flown twice for determinism.
    /// <para>Acceptance at each seam, against the spec's numbers: the launch window's plane holds the Moon at the arrival
    /// (<see cref="Spatium.Core.Planning.ILaunchWindowCalculator"/>'s rule); ascent to 200 ± 5 km at i = 28.5 ± 0.05° on the second stage
    /// with Δv expended 8.95–9.10 km/s (brief §A) and the third stage full; TLI on the free return 3,159 ± 15 m/s (brief §C, non-planar),
    /// flown with the fixed-vector loss of the brief (≤ the 3,240 budget line: planned + predicted loss + 10), EXEC's remaining ≤ 0.02 m/s, the
    /// pilot staging only where EXEC waits; MCC ≤ 30 m/s (RM row 3) leaving periselene 100–120 km on a free return; the SOI change at
    /// the predicted instant; LOI ≤ 940 m/s (RM row 4) into 100–130 km; the deorbit within 1 m/s of the Hohmann value for the orbit
    /// flown; DESCENT lands inside <see cref="TouchdownLimits"/> within 100 m of the site with ≤ 2,100 m/s from PDI and the Sun
    /// 7–15° up; no structural break, no stage fired but the five the pilot pressed, warp within its limits; a bit-identical second run.
    /// <para>The way home (M5 brief §A–§D, §J; S5 T4): ASCENT from the surface into 15 × 100 ± 0.5 km in the plane rule's plane (± 0.05°),
    /// the descent stage left on the ground ≥ 5 m away by T+3 s, ascent + circularisation 1,840 ± 25 m/s leaving 11.5 ± 0.1 t; TEI from
    /// Core's planner within its budget line, landing in the ocean; corrections ≤ 5 m/s to γ_EI −6.5 ± 0.1°; the guided entry at
    /// −6.5 ± 0.2° measured, 7.6 ± 0.5 g, splashdown in water at 8.5 ± 0.3 m/s within 5 km of the target, convective heat load 27.5 kJ/cm² ± 10 % with ½ T–S radiative on top and
    /// 20–35 kg of ablator (the RM β 611 row); every leg's Δv within its budget line (<c>MissionTargetCatalog</c>) and the return stage
    /// closing with ≥ 10 % of its propellant in reserve (brief §J); Core's mission record agreeing with the legs flown.</para>
    /// The report gives each leg's Δv planned and used, the propellant per stage, and the return's numbers.</para>
    /// </summary>
    [Category("LongRun")]
    public sealed class LunarMissionEndToEndTests
    {
        const double Degree = MathD.DegreesToRadians;

        /// <summary>M5's legs on the return stage (the budget lines, <c>MissionTargetCatalog</c>; M5 brief §J): lunar ascent 1,850, TEI 950, return corrections 30 m/s.</summary>
        static readonly double LunarAscent = LunarMission.BudgetOf("lunar_ascent"), Tei = LunarMission.BudgetOf("tei"), ReturnCorrections = LunarMission.BudgetOf("mcc_return");

        /// <summary>The 10 % propellant reserve every in-space stage carries over its listed Δv (RM §2.2).</summary>
        const double Reserve = 0.10;

        [SetUp]
        public void OnlyWhenRequested() => LongRunGate.RequireRequest();

        [Test]
        public void The_reference_mission_flies_from_the_Cape_pad_to_the_Moon_and_back_to_a_splashdown_in_one_run()
        {
            var watch = Stopwatch.StartNew();
            var mission = new LunarMission();
            try
            {
                mission.FlyThereAndBack();
            }
            finally
            {
                TestContext.WriteLine($"{(mission.Lola ? "LOLA" : "spherical (LOLA grids absent)")} Moon; first run {watch.Elapsed.TotalSeconds:F1} s wall");
                TestContext.WriteLine(mission.Log.ToString());
                TestContext.WriteLine(Report(mission));
                TestContext.WriteLine(SystemsReport(mission));
            }

            AssertSeams(mission);
            AssertReturn(mission);
            AssertSystems(mission);

            var again = new LunarMission();
            again.FlyThereAndBack();
            TestContext.WriteLine($"both runs {watch.Elapsed.TotalSeconds:F1} s wall");
            Assert.That(again.Legs.Count, Is.EqualTo(mission.Legs.Count));
            for (int i = 0; i < mission.Legs.Count; i++)
            {
                Assert.That(again.Legs[i].Hash, Is.EqualTo(mission.Legs[i].Hash), $"determinism: the universe after '{mission.Legs[i].Name}' bit-identical on a second run");
            }
        }

        static void AssertSeams(LunarMission m)
        {
            Assert.That(m.Legs.Count, Is.EqualTo(17), "every leg flown: " + m.Legs[m.Legs.Count - 1].Name + " — " + m.Legs[m.Legs.Count - 1].Outcome);

            LunarMissionLeg ascent = m.Leg("ascent"), tli = m.Leg("TLI"), mcc = m.Leg("MCC"), loi = m.Leg("LOI"), deorbit = m.Leg("deorbit"), descent = m.Leg("descent");
            // Launch window (the Core rule) and the ascent (brief §A).
            Assert.That(System.Math.Abs(m.LiftOff - m.Window.LaunchTime), Is.LessThan(0.1), "lift-off in the window");
            Assert.That(System.Math.Abs(m.MoonOutOfPlane), Is.LessThan(0.5 * Degree), "the parking plane holds the Moon at the arrival (B-plane miss ≲ 3,000 km)");
            Assert.That(ascent.Periapsis, Is.EqualTo(200e3).Within(5e3));
            Assert.That(ascent.Apoapsis, Is.EqualTo(200e3).Within(5e3));
            Assert.That(ascent.Used, Is.InRange(8950.0, 9100.0), "Δv expended (brief §A)");
            Assert.That(ascent.ThirdStage, Is.EqualTo(m.ThirdStageLoaded).Within(1.0), "the third stage untouched in the parking orbit");
            Assert.That(m.Ascent.Structure.MaxUtilisation, Is.LessThan(1.0), "no joint failed in the ascent");
            // The summary's PLANNED (S6 T6): the descent's guidance predicts braking only, so its leg carries no estimate (omitted, not short).
            Assert.That(m.Sim.Universe.Mission.Leg("descent").Estimated, Is.EqualTo(0), "no braking-only est. on the powered descent");
            Assert.That(m.Sim.Universe.Mission.Leg("ascent").Estimated, Is.GreaterThan(0), "the ascent keeps its program's prediction");

            // TLI (brief §B/§C).
            Assert.That(tli.Planned, Is.EqualTo(3158.7).Within(15.0), "the free return's Δv (brief §C: 3,159 ± 15 non-planar)");
            Assert.That(tli.Used, Is.LessThanOrEqualTo(LunarMission.BudgetOf("tli")), "TLI within its budget line (MissionTargetCatalog, one home: planned + the predicted finite-burn loss + 10)");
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
            // S6 T11: the Sun behind the approach (Core's rule, 30° cone), so the braking is flown in sunlight: at PDI, ~16° of arc up-range
            // and toward the Sun, it stands higher than at the site by about that arc (11° + 16° ≈ 27°; at least the band's floor).
            Assert.That(m.SunOffTailAtTouchdown, Is.LessThanOrEqualTo(Spatium.Core.Planning.OutboundPlanningSettings.Default.SunBehindCone), "the Sun behind the approach");
            Assert.That(m.SunAtPdi, Is.GreaterThan(m.SunAtTouchdown + 0.5 * m.PdiRange / TestBodies.MoonRadius), "PDI in sunlight, the Sun higher toward it");
            Assert.That(descent.Descent, Is.GreaterThan(0.0), "propellant left in the descent stage");
            Assert.That(descent.Return, Is.EqualTo(m.ReturnLoaded).Within(1.0), "the return stage untouched");
            Assert.That(m.TerrainCommitted, Is.LessThan(deorbit.Start), "the Moon's ground committed before the descent orbit");

            // Whole-run seams.
            Assert.That(m.Sim.Events.Broken.FindAll(b => b.Vehicle == m.Vehicle.Id), Is.Empty, "no structural break on the vehicle");
            // Gate B1: a stage dropped with usable propellant asks twice — the S3 disposal (S3 keeps its restart and propellant) and the
            // return stage's jettison (its reserve); the TLI pair drops a spent S2 on one press.
            Assert.That(m.ConfirmPresses, Is.EqualTo(2), "the S3 disposal and the return stage's jettison each confirmed");
            Assert.That(m.StagePresses, Is.EqualTo(6), "staged only where the pilot pressed: one STAGE prompt in TLI (the staging pair), the S3 disposal (2), the descent engine and the return stage's jettison (2)");
            Assert.That(m.Vehicle.CurrentStage, Is.EqualTo(TestLv9.AscentStageLimit + 6), "no unplanned staging: the lift-off's release and ignition by ASCENT, the jettison by the pilot");
            Assert.That(m.WarpViolations, Is.Zero, "off rails only at physics warp");
        }

        static void AssertReturn(LunarMission m)
        {
            LunarMissionLeg ascent = m.Leg("lunar ascent"), circularise = m.Leg("circularise"), tei = m.Leg("TEI"), entry = m.Leg("entry");
            // Lunar ascent (brief §A acceptance).
            Assert.That(m.DescentStageSituation, Is.EqualTo(Situation.Landed), "the descent stage stays on the surface");
            Assert.That(m.SeparationAt3s, Is.GreaterThanOrEqualTo(5.0), "separation ≥ 5 m by T+3 s (the release rule)");
            Assert.That(m.InsertionPeriapsis, Is.EqualTo(15e3).Within(500.0), "insertion periapsis (cut-off at γ 0: ±0.5 km ≈ ±0.05°)");
            Assert.That(m.InsertionApoapsis, Is.EqualTo(100e3).Within(500.0));
            Assert.That(m.PlaneError, Is.LessThanOrEqualTo(0.05 * Degree), "the orbit in the program's plane");
            Assert.That(m.PlaneRuleError, Is.LessThanOrEqualTo(0.05 * Degree), "the program's plane through the site and v̂∞ (the plane rule)");
            Assert.That(ascent.Used + circularise.Used, Is.EqualTo(1840.0).Within(25.0), "ascent + circularisation (brief §A: 1,828 prograde)");
            Assert.That(ascent.Used + circularise.Used, Is.LessThanOrEqualTo(LunarAscent), "within the lunar-ascent budget line");
            Assert.That(m.MassAfterCircularisation, Is.EqualTo(11.5e3).Within(100.0), "mass after circularisation (brief §A)");

            // TEI and the corrections (brief §B).
            Assert.That(m.TeiProposal.Found, Is.True);
            Assert.That(tei.Used, Is.LessThanOrEqualTo(Tei), "TEI within its budget line");
            Assert.That(m.PredictedKind, Is.EqualTo(Spatium.Core.Terrain.SurfaceKind.Water), "the planned landing in the ocean");
            Assert.That(m.CorrectionsTotal, Is.LessThanOrEqualTo(5.0), "return corrections ≤ 5 m/s (brief §B)");
            Assert.That(m.GammaBeforeEntry, Is.EqualTo(-6.5 * Degree).Within(0.1 * Degree), "γ_EI after the corrections");

            // Entry and splashdown (brief §D–§G).
            Assert.That(m.EntryOutcome, Is.EqualTo(ProgramOutcome.Completed));
            Assert.That(m.MeasuredInterfaceGamma, Is.EqualTo(-6.5 * Degree).Within(0.2 * Degree), "EI at −6.5 ± 0.2°");
            Assert.That(m.PeakG, Is.EqualTo(7.6).Within(0.5), "peak g (RM β 611 row: 7.6)");
            Assert.That(m.EntryMiss, Is.LessThanOrEqualTo(5000.0), "splashdown within 5 km of the target");
            Assert.That(m.Splash, Is.Not.Null);
            Assert.That(m.Splash.Surface, Is.EqualTo(Spatium.Core.Terrain.SurfaceKind.Water), "in the ocean");
            Assert.That(m.Splash.Outcome, Is.EqualTo(TouchdownOutcome.Landed), "within the splashdown limits");
            Assert.That(m.Splash.SinkRate, Is.EqualTo(8.5).Within(0.3), "splashdown speed (brief §F)");
            // Heating (S5 T9, astrodynamics review A4): the convective load against the RM β 611 row (27.5 kJ/cm² ± 10 %); the radiative
            // part, ½ Tauber–Sutton, against the astrodynamicist's full-correlation figures for this prograde (e2e-like) entry — 3.0 MW/m²
            // and 7.7 kJ/cm², so 1.5 MW/m² and 3.85 kJ/cm² ± 20 % (the as-flown entry is not the reference's exact one); the ablator with it.
            Assert.That((m.HeatLoad - m.RadiativeHeatLoad) / 1e7, Is.EqualTo(27.5).Within(10).Percent, "convective heat load (RM β 611 row)");
            Assert.That(m.PeakRadiativeFlux / 1e6, Is.EqualTo(1.5).Within(20).Percent, "peak radiative flux (½ T–S)");
            Assert.That(m.RadiativeHeatLoad / 1e7, Is.EqualTo(3.85).Within(20).Percent, "radiative heat load (½ T–S)");
            Assert.That(m.AblatorUsed, Is.InRange(20.0, 35.0), "ablator used (brief §E)");
            Assert.That(m.Vehicle.Situation, Is.EqualTo(Situation.Splashed));

            // The return stage closes (brief §J): ≥ 10 % of what it burnt left in reserve.
            Assert.That(m.ReturnRemaining, Is.GreaterThanOrEqualTo(Reserve * m.ReturnUsed), "the return stage's reserve");

            // Core's mission record agrees with the legs flown.
            var record = m.Sim.Universe.Mission;
            Assert.That(record.UsedOn("lunar_ascent"), Is.EqualTo(ascent.Used).Within(1.0), "record: lunar ascent (the program's burn)");
            Assert.That(record.UsedOn("circularise"), Is.EqualTo(circularise.Used).Within(1.0), "record: its circularisation, a leg of its own (UX gate B9)");
            Assert.That(record.UsedOn("tei"), Is.EqualTo(tei.Used).Within(0.5), "record: TEI");
            Assert.That(record.UsedOn("mcc_return"), Is.EqualTo(m.CorrectionsTotal).Within(0.1), "record: return corrections");
            Assert.That(record.UsedOn("loi"), Is.EqualTo(m.Leg("LOI").Used).Within(0.5), "record: LOI");
            Assert.That(record.UsedOn("tli"), Is.EqualTo(m.Leg("TLI").Used).Within(1.0), "record: TLI");
            Assert.That(record.TryGetFirst(Spatium.Core.Mission.MissionEventKind.Splashdown, out var splash), Is.True);
            Assert.That(splash.Surface, Is.EqualTo(Spatium.Core.Terrain.SurfaceKind.Water));
            foreach (Spatium.Core.Mission.MissionEventKind kind in new[]
                     {
                         Spatium.Core.Mission.MissionEventKind.LiftOff, Spatium.Core.Mission.MissionEventKind.OrbitReached, Spatium.Core.Mission.MissionEventKind.Landing,
                         Spatium.Core.Mission.MissionEventKind.SurfaceLiftOff, Spatium.Core.Mission.MissionEventKind.EntryInterface,
                         Spatium.Core.Mission.MissionEventKind.Drogues, Spatium.Core.Mission.MissionEventKind.Mains,
                     })
            {
                Assert.That(record.TryGetFirst(kind, out _), Is.True, $"record: {kind}");
            }
        }

        /// <summary>
        /// The living vehicle on the nominal procedure (M6 brief §8 acceptance; S6 T4): the bus never down and the crew nominal throughout;
        /// the brief's margins where its procedure and ours agree (its own floors as the limits); everything else reported.
        /// </summary>
        static void AssertSystems(LunarMission m)
        {
            // S6 T11, the landing azimuth: DESCENT lays the booms level and square to the Sun's azimuth before PDI and lands so (sin ψ = 1). Its
            // floor: were they only across the track, with the Sun e up and θ off the tail they would be 90° − θ from its azimuth, so
            // sin ψ = √(1 − cos²e·sin²θ) (M6 brief §4 with Δaz = 90° − θ); 0.02 for the settled tilt and the dead-band.
            double e = m.SunAtTouchdown, theta = m.SunOffTailAtTouchdown;
            double across = System.Math.Sqrt(1 - System.Math.Pow(System.Math.Cos(e) * System.Math.Sin(theta), 2));
            Assert.That(m.SurfacePower.Wings[0].SinPsi, Is.GreaterThanOrEqualTo(across - 0.02), "the wings' booms across the track, the Sun behind: designed surface power");

            Assert.That(m.SystemEvents(VehicleSystemEventKind.BusDead), Is.Empty, "the bus never fails on the nominal procedure");
            Assert.That(m.SystemEvents(VehicleSystemEventKind.CrewLost), Is.Empty, "the crew nominal throughout");
            Assert.That(m.SystemEvents(VehicleSystemEventKind.AppendageLost), Is.Empty, "no wing or antenna torn off: stowed for every burn over its limit");
            Assert.That(m.Leg("TLI").SocMin, Is.GreaterThanOrEqualTo(0.65), "brief §8: TLI cut-off, stowed throughout, min ≥ 65 %");
            Assert.That(m.SplashStateOfCharge, Is.GreaterThanOrEqualTo(0.85), "brief §8: capsule ≥ 85 % at splashdown (calc. 88 %)");
            Assert.That(m.RecoveryStateOfCharge, Is.GreaterThanOrEqualTo(0.40), "brief §8: ≥ 40 % after 4 h of recovery (calc. 45 %)");
            // Brief §5: R uses ≈ 85–105 kg (inertias and slews (U ±50 %)), "≥ 290 left at jettison": held to its stated uncertainty, ≤ 1.5 × 105 kg used.
            Assert.That(m.AtJettison["RCS R"], Is.GreaterThanOrEqualTo(TestSystems.ServiceRcs - 1.5 * 105), "brief §5: R RCS used within 1.5 × 105 kg");
            Assert.That(m.AtSplashdown["RCS capsule"], Is.GreaterThanOrEqualTo(35.0), "brief §8: capsule RCS ≥ 35 kg at splashdown");
            // The capsule's reserves are untouched at splashdown: the service's pools outlast the flight (brief §8: O2 5.0, water 10, LiOH 3.2 kg).
            // The capsule's reserves open at the jettison (the service's left with it) and are drawn at the BVAD rates for 2 crew to splashdown.
            // (1e-4 kg: the jettison is timed to the frame the pilot pressed, its step a few hundredths of a second later.)
            double crewDays = 2 * (m.SplashTime - m.JettisonTime) / 86400;
            Assert.That(m.AtSplashdown["O2"], Is.EqualTo(5.0 - 0.84 * crewDays).Within(1e-4), "brief §8: capsule O2 5.0 kg less the jettison → splash draw");
            Assert.That(m.AtSplashdown["water"], Is.EqualTo(10.0 - 3.0 * crewDays).Within(1e-4), "brief §8: capsule water 10 kg less the draw");
            Assert.That(m.AtSplashdown["LiOH"], Is.EqualTo(3.2 - 1.6 * crewDays).Within(1e-4), "brief §8: capsule LiOH 3.2 kg less the draw");
        }

        /// <summary>The systems report: per leg the state of charge's range, and the amounts the brief's §8 table lists.</summary>
        static string SystemsReport(LunarMission m)
        {
            var text = new StringBuilder();
            text.AppendLine("| Leg | SoC min | SoC max | RCS S2 kg | RCS S3 kg | RCS R kg | RCS capsule kg | MET at end |");
            text.AppendLine("|---|---|---|---|---|---|---|---|");
            foreach (LunarMissionLeg leg in m.Legs)
            {
                text.AppendLine($"| {leg.Name} | {Num(leg.SocMin * 100, "F1")} % | {Num(leg.SocMax * 100, "F1")} % | {Num(leg.RcsS2, "F1")} | {Num(leg.RcsS3, "F1")} | " +
                                $"{Num(leg.RcsR, "F1")} | {Num(leg.RcsC, "F1")} | {m.Elapsed(leg.End)} |");
            }

            text.Append("at jettison:");
            foreach (var pair in m.AtJettison)
            {
                text.Append($" {pair.Key} {pair.Value:F1} kg;");
            }

            text.AppendLine();
            text.Append("at splashdown:");
            foreach (var pair in m.AtSplashdown)
            {
                text.Append($" {pair.Key} {pair.Value:F1} kg;");
            }

            text.AppendLine($" SoC {m.SplashStateOfCharge:P1}, after 4 h {m.RecoveryStateOfCharge:P1}");
            text.AppendLine($"lowest SoC flown by the capsule's bus {m.Vehicle.Systems.MinimumStateOfCharge:P1}");
            var surface = m.SurfacePower;
            text.AppendLine($"surface (landed heading): SoC {surface.StateOfCharge:P1}, wings {surface.Generation:F0} W (sin ψ {(surface.Wings != null && surface.Wings.Count > 0 ? surface.Wings[0].SinPsi : double.NaN):F2}), " +
                            $"load {surface.Load:F0} W, bus empty in {surface.EmptyIn / 3600:F1} h (NaN: not within 48 h); edge-on {surface.WingsEdgeOn}");
            int los = 0, moon = 0, aos = 0;
            foreach (VehicleSystemEvent e in m.Sim.Events.Systems)
            {
                los += e.Kind == VehicleSystemEventKind.SignalLost ? 1 : 0;
                moon += e.Kind == VehicleSystemEventKind.SignalLost && e.Body == LunarMission.Moon ? 1 : 0;
                aos += e.Kind == VehicleSystemEventKind.SignalAcquired ? 1 : 0;
            }

            text.AppendLine($"LOS {los} (behind the Moon {moon}), AOS {aos}; coverage {m.FlightCoverage:P1} of MET");
            foreach (VehicleSystemEvent e in m.Sim.Universe.Mission.SystemEvents)
            {
                if (e.Kind != VehicleSystemEventKind.SignalLost && e.Kind != VehicleSystemEventKind.SignalAcquired)
                {
                    text.AppendLine($"  record: {m.Elapsed(e.Time)} {e}");
                }
            }

            return text.ToString();
        }

        /// <summary>The mission report: per leg the budget line, Δv planned and used, the margin, the propellant per stage and the mission time.</summary>
        static string Report(LunarMission m)
        {
            var text = new StringBuilder();
            text.AppendLine("| Leg | Stage | Budget m/s | Planned m/s | Used m/s | Margin m/s | S3 t | D t | R t | MET at end | state hash |");
            text.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|");
            foreach (LunarMissionLeg leg in m.Legs)
            {
                text.AppendLine($"| {leg.Name} | {leg.Stage} | {Num(leg.Budget, "F0")} | {Num(leg.Planned, "F1")} | {Num(leg.Used, "F1")} | {Num(leg.Budget - leg.Used, "F0")} | " +
                                $"{Num(leg.ThirdStage / 1000, "F2")} | {Num(leg.Descent / 1000, "F2")} | {Num(leg.Return / 1000, "F2")} | {m.Elapsed(leg.End)} | {leg.Hash:X16} |");
            }

            double ve = TestLv9.LanderIspVac * PhysicalConstants.StandardGravity, m5 = LunarAscent + Tei + ReturnCorrections;
            double needed = m.ReturnStackMass * (1 - System.Math.Exp(-m5 / ve));
            text.AppendLine($"descent stage: {m.DescentLoaded / 1000:F2} t loaded, {m.Leg("descent")?.Descent / 1000:F2} t left at touchdown " +
                            $"(RM §2.3: 3.89 t reserve); third stage dropped with {m.Leg("TLI")?.ThirdStage / 1000:F2} t");
            text.AppendLine($"return stage + capsule on the Moon: {m.ReturnStackMass / 1000:F2} t, {m.ReturnLoaded / 1000:F2} t propellant, Δv {m.ReturnStageDeltaV:F0} m/s; " +
                            $"M5 needs {m5:F0} m/s (ascent {LunarAscent:F0} + TEI {Tei:F0} + MCC {ReturnCorrections:F0}) = {needed / 1000:F2} t, {(1 + Reserve) * needed / 1000:F2} t with " +
                            $"the 10 % reserve → margin {(m.ReturnLoaded - (1 + Reserve) * needed) / 1000:+0.00;−0.00} t, {m.ReturnStageDeltaV - m5:+0;−0} m/s");
            text.AppendLine($"lunar ascent: {m.InsertionApoapsis / 1000:F2} × {m.InsertionPeriapsis / 1000:F2} km, plane {m.PlaneError / Degree:F3}° (rule {m.PlaneRuleError / Degree:F3}°), " +
                            $"Δv {m.AscentDeltaV:F1} + {m.Leg("circularise")?.Used:F1} m/s, {m.MassAfterCircularisation / 1000:F3} t; D separation {m.SeparationAt3s:F1} m at T+3 s");
            text.AppendLine($"TEI: {m.TeiReturnTime / 86400:F1} d, {m.TeiRevolutionsWaited} revolutions waited; {m.TeiProposal}; γ_EI after TEI {m.FlownGammaAfterTei / Degree:F3}°, " +
                            $"corrections {m.CorrectionsTotal:F2} m/s, γ_EI before entry {m.GammaBeforeEntry / Degree:F3}°, measured {m.MeasuredInterfaceGamma / Degree:F3}°");
            text.AppendLine($"return stage: {m.ReturnUsed / 1000:F3} t burnt, {m.ReturnRemaining / 1000:F3} t left = {m.ReturnRemaining / m.ReturnUsed:P1} of what it burnt " +
                            $"(margin over the 10 % reserve {(m.ReturnRemaining - Reserve * m.ReturnUsed) / 1000:+0.000;−0.000} t)");
            text.AppendLine($"entry: peak {m.PeakG:F2} g, flux {m.PeakFlux / 1e6:F3} MW/m² (convective {m.PeakConvectiveFlux / 1e6:F3}, radiative {m.PeakRadiativeFlux / 1e6:F3}), load {m.HeatLoad / 1e7:F2} kJ/cm² (radiative {m.RadiativeHeatLoad / 1e7:F2}), ablator {m.AblatorUsed:F1} kg, miss {m.EntryMiss / 1000:F2} km, " +
                            $"reversals {m.Reversals}, {m.EntryPredictions} predictions; splash " +
                            (m.Splash == null ? "none" : $"{m.Splash.Surface} {m.Splash.SinkRate:F2} m/s at {m.Splash.Location.Latitude / Degree:F2}, {m.Splash.Location.Longitude / Degree:F2}") +
                            $"; mission elapsed {m.Elapsed(m.Sim.Universe.Time)}");
            text.AppendLine("mission record (Core): legs " + string.Join(", ", m.Sim.Universe.Mission.Legs.ConvertAll(l => $"{l.LegId} {l.Used:F1}/{l.Planned:F1} ({l.Burns})")));
            foreach (var e in m.Sim.Universe.Mission.Events)
            {
                text.AppendLine($"  {m.Elapsed(e.Time)} {e}");
            }

            text.AppendLine($"checkpoints: {string.Join(", ", System.Linq.Enumerable.Select(m.Sim.Checkpoints.Checkpoints, c => $"{c.Kind}@{m.Elapsed(c.Time)}"))}");
            text.AppendLine($"launch window: lift-off {(m.Window.LaunchTime - LunarMission.GameStart) / 86400:F3} d after the game's start; Moon δ {m.Window.TargetDeclination / Degree:F2}°, " +
                            $"{m.MoonOutOfPlane / Degree:F2}° out of the parking plane at the arrival; landing pass {m.OrbitsWaited} orbits after LOI, crossrange " +
                            $"{m.LandingCrossrange / 1000:F2} km, plane change {m.PlaneChange:F1} m/s; TLI ORIENT {m.OrientTime:F0} s; capped frames {m.CappedFrames}");
            return text.ToString();
        }

        static string Num(double value, string format) => double.IsNaN(value) ? "—" : value.ToString(format, System.Globalization.CultureInfo.InvariantCulture);
    }
}
