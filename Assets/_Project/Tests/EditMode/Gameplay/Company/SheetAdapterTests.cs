using System;
using System.Collections.Generic;
using System.Threading;
using NUnit.Framework;
using Spatium.Company.Flight;
using Spatium.Company.Random;
using Spatium.Company.Rules;
using Spatium.Company.Scenarios;
using Spatium.Company.State;
using Spatium.Core.Math;
using Spatium.Core.Proving;
using Spatium.Core.Sheets;
using Spatium.Gameplay.Company.Proving;
using Spatium.Tests.EditMode.Core.Support;
using Spatium.Tests.EditMode.Core.Support.Sheets;
using Spatium.Tests.EditMode.Sim;

namespace Spatium.Tests.EditMode.Gameplay.Company
{
    /// <summary>
    /// The company's flight side over the real simulation, wired by hand on the test parts (the 3.7 m family: 16 m booster sections, a
    /// 6 m upper tank with 16 m sections above it) and the year-one scenario's ids.
    /// </summary>
    public sealed class AdapterRig
    {
        public const double Deg = MathD.DegreesToRadians;

        public AdapterRig(AscentTrimSettings trim)
        {
            Scenario = new YearOneScenario().Load();
            Mapping = new SheetMapping(new SheetMappingSettings("test-parts-1",
                new[] { SheetStageRule.Linear(3.7, 0, 16), SheetStageRule.Linear(3.7, -10, 16) },
                new[] { new SheetPart("torch", "Torch", "engine_booster"), new SheetPart("vela", "Vela", "engine_vacuum"), new SheetPart("hal", "Halcyon", "") },
                new[] { new SheetPart("std", "Standard nose cover", TestSheets.Fairing) },
                new[]
                {
                    new FlightDestination("leo", AscentMission.TargetAltitude, System.Math.Abs(TestVehicles.Cape.Location.Latitude), 0, true),
                    new FlightDestination("polar", AscentMission.TargetAltitude, 90 * Deg, 0, true),
                    new FlightDestination("high", AscentMission.TargetAltitude, System.Math.Abs(TestVehicles.Cape.Location.Latitude), 2440, false),
                    new FlightDestination("moon", AscentMission.TargetAltitude, System.Math.Abs(TestVehicles.Cape.Location.Latitude), 3150, false),
                },
                liftoffFloor: 1.0, minimumDrawnPayload: 100, trimPayloadShare: 0.9));
            SheetEstimate hall = TestSheets.Estimate();
            Designs = new SheetDesigns(Mapping, TestSheets.Builder(), hall, TestVehicles.Cape);
            Random = new KeyedRandom();
            Variation = new FlightVariation(new FlightVariationSettings(20, 30, 40, 1.0 / 3500, 200, 12345), Random);
            Estimator = new RememberedFlightEstimator(new SheetFlightEstimator(Mapping, Designs, hall, SheetEstimateSettings.Default, TestVehicles.Cape, Variation));
            SheetMapper = new SheetMapper();
            Fingerprint = new ProofFingerprint(Estimator);
            Performance = new DesignPerformance(Estimator, Fingerprint, SheetMapper);
            Desk = new ProofDesk(Scenario, Estimator, Fingerprint, SheetMapper);
            var runner = new AscentRunner(TestSimulation.EarthFactory());
            Flights = new SimulationProofFlights(Mapping, Designs, Estimator,
                new FlightProof(new AscentTrim(runner, new PadReadout(TestSimulation.EarthFactory()), trim), runner, trim), TestVehicles.Cape);
        }

        public Spatium.Company.Definitions.ScenarioDefinition Scenario { get; }
        public SheetMapping Mapping { get; }
        public SheetDesigns Designs { get; }
        public IKeyedRandom Random { get; }
        public FlightVariation Variation { get; }
        public IFlightEstimator Estimator { get; }
        public SheetMapper SheetMapper { get; }
        public ProofFingerprint Fingerprint { get; }
        public DesignPerformance Performance { get; }
        public ProofDesk Desk { get; }
        public SimulationProofFlights Flights { get; }

        /// <summary>LV-1's class as a company sheet: three 16 m sections under nine boosters, the 6 m upper tank on one vacuum engine (the spike's #7).</summary>
        public static DesignSheet Lv1Class => new DesignSheet(new StageDesign("torch", 9, 3), new StageDesign("vela", 1, 1), "std");

        public static AdapterRig Fast() => new AdapterRig(AscentTrimSettings.Default(AscentMission.Lv1Parameters, 1));
    }

    /// <summary>The adapter's instant side (S8 T1): the sheet mapping both ways, and the company's estimate against the hall estimate it is made from.</summary>
    public sealed class SheetAdapterTests
    {
        [Test]
        public void A_company_sheet_maps_to_a_rocket_sheet_and_back_field_for_field()
        {
            AdapterRig rig = AdapterRig.Fast();
            var sheet = new FlightSheet(new[] { new StageSheet("torch", 8, 2), new StageSheet("vela", 1, 2) }, "std");
            Assert.That(rig.Mapping.TryToRocketSheet(sheet, 12345, out RocketSheet rocket, out string mapProblem), Is.True, mapProblem);

            Assert.That(rocket.PayloadMass, Is.EqualTo(12345));
            Assert.That(rocket.FairingId, Is.EqualTo(TestSheets.Fairing));
            Assert.That(rocket.Stages.Count, Is.EqualTo(2));
            Assert.That(rocket.Stages[0].Diameter, Is.EqualTo(3.7));
            Assert.That(rocket.Stages[0].TankLength, Is.EqualTo(32.0), "two 16 m sections");
            Assert.That(rocket.Stages[0].EngineId, Is.EqualTo("engine_booster"));
            Assert.That(rocket.Stages[0].EngineCount, Is.EqualTo(8));
            Assert.That(rocket.Stages[1].TankLength, Is.EqualTo(22.0), "the 6 m tank and one 16 m section");
            Assert.That(rocket.Stages[1].EngineId, Is.EqualTo("engine_vacuum"));
            Assert.That(rocket.Stages[1].EngineCount, Is.EqualTo(1));

            FlightSheet back = rig.Mapping.ToFlightSheet(rocket);
            Assert.That(back.FairingId, Is.EqualTo(sheet.FairingId));
            Assert.That(back.Stages.Count, Is.EqualTo(sheet.Stages.Count));
            for (int k = 0; k < sheet.Stages.Count; k++)
            {
                Assert.That(back.Stages[k].EngineId, Is.EqualTo(sheet.Stages[k].EngineId));
                Assert.That(back.Stages[k].EngineCount, Is.EqualTo(sheet.Stages[k].EngineCount));
                Assert.That(back.Stages[k].TankSteps, Is.EqualTo(sheet.Stages[k].TankSteps));
            }

            // Gate-4 S1: an engine the scenario offers and the parts lack is a plain problem through the contract, never an exception.
            var halcyon = new FlightSheet(new[] { new StageSheet("hal", 5, 2), new StageSheet("vela", 1, 1) }, "std");
            Assert.That(rig.Mapping.TryToRocketSheet(halcyon, 1000, out _, out string why), Is.False);
            Assert.That(why, Is.EqualTo("the parts have no Halcyon"));
            Assert.That(rig.Estimator.BuildProblem(halcyon), Is.EqualTo("the parts have no Halcyon"));
            Assert.That(rig.Estimator.MaxPayloadKg(halcyon, "leo"), Is.EqualTo(0));
            Assert.That(rig.Estimator.Estimate(halcyon, "leo", 1000).ClearsLiftoffFloor, Is.False);
            var state = new CompanyState();
            state.Designs.Add(new DesignState { Id = "d1", Name = "Wren", Block = 1, Sheet = new DesignSheet(new StageDesign("hal", 5, 2), new StageDesign("vela", 1, 1), "std") });
            Assert.DoesNotThrow(() => rig.Desk.RequestFor(state, state.Designs[0]), "asking for its proofs writes records that carry nothing");
            Assert.That(rig.Mapping.TryToRocketSheet(new FlightSheet(new[] { new StageSheet("nova", 5, 2), new StageSheet("vela", 1, 1) }, "std"), 1000, out _, out why), Is.False);
            Assert.That(why, Does.Contain("nova"));

            // A table rule builds only the tanks the sections make (the real year's booster: 32, 38, 48, 54, 64 m).
            SheetStageRule table = SheetStageRule.Table(3.7, new[] { 32.0, 38, 48, 54, 64 });
            Assert.That(table.TryTankLength(2, out double length) && length == 38);
            Assert.That(table.TryTankLength(6, out _), Is.False);
            Assert.That(table.TryTankLength(0, out _), Is.False);
            Assert.That(table.Steps(54.2), Is.EqualTo(4));
        }

        [Test]
        public void The_companys_estimate_is_the_hall_estimate_of_the_drawn_vehicle()
        {
            AdapterRig rig = AdapterRig.Fast();
            FlightSheet sheet = rig.SheetMapper.ToFlight(AdapterRig.Lv1Class);
            Assert.That(rig.Designs.TryDraw(sheet, out SheetVehicle vehicle, out string problem), Is.True, problem);
            SheetEstimateResult hall = TestSheets.Estimate().Estimate(vehicle.Mass, TestSheets.LowOrbit, TestVehicles.Cape);

            // Drawn for what it carries: the structure is sized for (within a per cent of) the payload the hall estimates to low orbit.
            Assert.That(vehicle.DesignPayload, Is.EqualTo(hall.Payload).Within(0.01 * hall.Payload));
            var clock = System.Diagnostics.Stopwatch.StartNew();
            double max = rig.Estimator.MaxPayloadKg(sheet, "leo");
            double asked = clock.Elapsed.TotalMilliseconds;
            clock.Restart();
            for (int i = 0; i < 100; i++)
            {
                rig.Estimator.Estimate(sheet, "leo", 1000 + i);
            }

            TestContext.WriteLine($"instant side: a payload search {asked:F1} ms, an estimate {clock.Elapsed.TotalMilliseconds / 100:F2} ms (this machine, not asserted)");
            Assert.That(max, Is.EqualTo(hall.Payload).Within(0.002 * hall.Payload), "the hall's own payload (found to 0.1 %)");
            Assert.That(max, Is.EqualTo(17153).Within(0.10 * 17153), "LV-1's class: the proof of the spike's #7 carried 17.15 t");

            FlightEstimate drawn = rig.Estimator.Estimate(sheet, "leo", vehicle.DesignPayload);
            Assert.That(drawn.SpeedToSpareMs, Is.EqualTo(hall.Reserve).Within(1e-9));
            Assert.That(drawn.LiftoffThrustToWeight, Is.EqualTo(hall.LiftOffThrustToWeight).Within(1e-12));
            Assert.That(rig.Estimator.Estimate(sheet, "leo", max).SpeedToSpareMs, Is.EqualTo(0).Within(0.01), "nothing to spare at the most it carries");

            // The reserve share is the speed to spare as propellant of the last stage: Δv = v_e ln((m_b + share·m_p)/m_b).
            FlightEstimate light = rig.Estimator.Estimate(sheet, "leo", 0.8 * max);
            SheetStageMass upper = vehicle.Mass.Stages[1];
            SheetEstimateResult at = TestSheets.Estimate().Estimate(vehicle.Mass.WithPayload(0.8 * max), TestSheets.LowOrbit, TestVehicles.Cape);
            double burnout = at.Stages[1].BurnoutMass, exhaust = 9.80665 * upper.VacuumIsp;
            Assert.That(exhaust * System.Math.Log((burnout + light.ReserveFraction * upper.Propellant) / burnout), Is.EqualTo(light.SpeedToSpareMs).Within(1e-6));
            Assert.That(light.SpeedToSpareMs, Is.GreaterThan(100));

            // Polar from the Cape gives up the Earth's rotation along the azimuth (about 400 m/s): less payload; the transfer beyond a
            // parking orbit comes straight off the speed to spare.
            Assert.That(rig.Estimator.MaxPayloadKg(sheet, "polar"), Is.LessThan(0.95 * max).And.GreaterThan(0.6 * max));
            Assert.That(rig.Estimator.Estimate(sheet, "high", 1000).SpeedToSpareMs, Is.EqualTo(rig.Estimator.Estimate(sheet, "leo", 1000).SpeedToSpareMs - 2440).Within(1e-9));
            Assert.That(rig.Estimator.Proves("leo") && rig.Estimator.Proves("polar") && !rig.Estimator.Proves("high"));
            Assert.That(rig.Estimator.PayloadWithMarginKg(sheet, "leo", 150), Is.LessThan(max));
            Assert.That(rig.Estimator.Estimate(sheet, "leo", rig.Estimator.PayloadWithMarginKg(sheet, "leo", 150)).SpeedToSpareMs, Is.EqualTo(150).Within(0.01));

            // The parts take 1, 4, 5, 8 or 9 boosters: a sheet they cannot build carries nothing and is not said to lift off.
            FlightSheet seven = rig.SheetMapper.ToFlight(new DesignSheet(new StageDesign("torch", 7, 3), new StageDesign("vela", 1, 1), "std"));
            Assert.That(rig.Estimator.MaxPayloadKg(seven, "leo"), Is.EqualTo(0));
            Assert.That(rig.Estimator.Estimate(seven, "leo", 1000).ClearsLiftoffFloor, Is.False);
            Assert.That(rig.Estimator.BuildProblem(seven), Does.Contain("engines"), "and the reason reaches the company in plain words");
            Assert.That(rig.Estimator.BuildProblem(sheet), Is.Empty);
        }

        [Test]
        public void A_flight_on_proven_numbers_is_its_nominal_plus_its_own_variation()
        {
            AdapterRig rig = AdapterRig.Fast();
            var resolver = new ProvenFlightResolver(rig.Variation, new FlightVariationSettings(20, 30, 40, 1.0 / 3500, 200, 12345), rig.Random);
            var nominal = new FlightEstimate(200, 0.05, 1.4, 1.0, 0.9);
            FlightRequest Request(uint seed, FlightEstimate n) => new FlightRequest(rig.SheetMapper.ToFlight(AdapterRig.Lv1Class), "leo", 12000, FlightRiskProfile.None, seed, n);

            FlightResolution a = resolver.Resolve(Request(7, nominal)), again = resolver.Resolve(Request(7, nominal)), other = resolver.Resolve(Request(8, nominal));
            Assert.That(again.ActualSpeedToSpareMs, Is.EqualTo(a.ActualSpeedToSpareMs), "the same request, the same flight");
            Assert.That(other.ActualSpeedToSpareMs, Is.Not.EqualTo(a.ActualSpeedToSpareMs));
            Assert.That(a.Succeeded, Is.True, "200 m/s to spare covers the whole variation (20 + 30 + 40 m/s)");
            Assert.That(System.Math.Abs(a.ActualSpeedToSpareMs - 200), Is.LessThanOrEqualTo(90));
            // The reserve moves with the speed at the nominal's own rate (0.05 for 200 m/s), and the forecasts close in on the result.
            Assert.That(a.ActualReserveFraction, Is.EqualTo(0.05 * a.ActualSpeedToSpareMs / 200).Within(1e-12));
            Assert.That(System.Math.Abs(a.ReserveForecastAfterLiftoff - 0.05), Is.LessThanOrEqualTo(0.05 * 20 / 200 + 1e-12));
            Assert.That(System.Math.Abs(a.ReserveForecastAfterStaging - 0.05), Is.LessThanOrEqualTo(0.05 * 50 / 200 + 1e-12));

            FlightResolution shortOne = resolver.Resolve(Request(7, new FlightEstimate(-100, -0.03, 1.4, 1.0, 0.9)));
            Assert.That(shortOne.Failure.Kind, Is.EqualTo(FlightFailureKind.Shortfall), "100 m/s short of orbit before any variation: no day saves it");

            // The read-outs' shortfall chance is counted on the same variation: none with the whole of it to spare, a coin's toss with nothing.
            Assert.That(rig.Variation.ShortfallChance(90.001), Is.EqualTo(0));
            Assert.That(rig.Variation.ShortfallChance(-90.001), Is.EqualTo(1));
            Assert.That(rig.Variation.ShortfallChance(0), Is.EqualTo(0.5).Within(0.1));
        }
    }

    /// <summary>
    /// A proof flown for the company, end to end (S8 T1, LongRun): the estimate in the record at once, the simulation's Prove off the
    /// calling thread with its rehearsal stream, the result taken in by the proof desk, and the readers on proven numbers.
    /// </summary>
    [Category("LongRun")]
    public sealed class CompanyProofMissionTests
    {
        [SetUp]
        public void OnlyWhenRequested() => LongRunGate.RequireRequest();

        sealed class Stream : IProgress<ProofActivity>
        {
            public readonly List<ProofActivity> Heard = new List<ProofActivity>();

            public void Report(ProofActivity value)
            {
                lock (Heard)
                {
                    Heard.Add(value);
                }
            }
        }

        [Test]
        public void A_near_miss_that_flies_stays_a_near_miss_in_the_companys_verdict()
        {
            // Gate-4 S8: the adapter used to drop the simulation's "just short" whenever the design flew.
            Assert.That(SimulationProofFlights.KindOf(ProofFinding.JustShort), Is.EqualTo(ProofVerdictKind.JustShort));
            Assert.That(SimulationProofFlights.KindOf(ProofFinding.Flies), Is.EqualTo(ProofVerdictKind.Flies));
            var kinds = new HashSet<ProofVerdictKind>();
            foreach (ProofFinding finding in Enum.GetValues(typeof(ProofFinding)))
            {
                Assert.That(kinds.Add(SimulationProofFlights.KindOf(finding)), Is.True, finding + " has a verdict kind of its own");
            }
        }

        [TestCase("leo")]
        [TestCase("polar")]
        public void A_company_sheet_is_proven_by_flying_and_its_record_reads_proven(string destination)
        {
            int threads = System.Math.Max(1, Environment.ProcessorCount - 1);
            var rig = new AdapterRig(AscentTrimSettings.Default(AscentMission.Lv1Parameters, threads).SearchedFromTheSeed(2));
            var state = new CompanyState();
            state.Designs.Add(new DesignState { Id = "d1", Name = "Wren", Block = 1, Sheet = AdapterRig.Lv1Class });
            rig.Desk.RequestFor(state, state.Designs[0]);
            FlightSheet sheet = rig.SheetMapper.ToFlight(AdapterRig.Lv1Class);
            double estimate = rig.Estimator.MaxPayloadKg(sheet, destination);
            Assert.That(rig.Performance.Standing(state, sheet, destination).Basis, Is.EqualTo(PerformanceBasis.Awaited));
            Assert.That(rig.Performance.Standing(state, sheet, "high").Basis, Is.EqualTo(PerformanceBasis.EstimateOnly));
            Assert.That(rig.Performance.MaxPayloadKg(state, sheet, destination), Is.EqualTo(estimate));

            ProofTicket ticket = null;
            foreach (ProofTicket t in rig.Desk.Pending(state))
            {
                ticket = t.DestinationId == destination ? t : ticket;
            }

            var stream = new Stream();
            var clock = System.Diagnostics.Stopwatch.StartNew();
            ProofReport report = rig.Flights.Prove(ticket, CancellationToken.None, stream).GetAwaiter().GetResult();
            TestContext.WriteLine($"{destination}: estimate {estimate / 1000:F2} t, proven {report.PayloadKg / 1000:F2} t, reserve {report.ReserveMs:F0} m/s at " +
                                  $"{report.DesignPayloadKg / 1000:F2} t, {report.Flights} flights, {clock.Elapsed.TotalSeconds:F1} s on {threads} threads; kick " +
                                  $"{report.Program.PitchKickRad * MathD.RadiansToDegrees:F1}° at {report.Program.PitchOverSpeedMs:F0} m/s, azimuth " +
                                  $"{report.Program.LaunchAzimuthRad * MathD.RadiansToDegrees:F1}°");
            Assert.That(rig.Desk.Accept(state, report).Accepted);

            Assert.That(report.Flies, Is.True, report.Verdict.Kind.ToString());
            // Gate-4 S8: the verdict crosses as a kind and its numbers, and the record keeps them — no sentence in the save.
            Assert.That(report.Verdict.Kind, Is.EqualTo(ProofVerdictKind.Flies).Or.EqualTo(ProofVerdictKind.JustShort));
            DesignProof record = state.Proofs.Find(p => p.DestinationId == destination);
            Assert.That(record.Verdict, Is.EqualTo(report.Verdict.Kind));
            Assert.That(record.Reason, Is.Empty);
            Assert.That(report.UpperStageDeltaVMs, Is.GreaterThan(2000).And.LessThan(8000), "the upper stage's whole speed, from the launch facts (gate-4 S6)");
            Assert.That(report.ReserveFraction, Is.EqualTo(report.ReserveMs / report.UpperStageDeltaVMs).Within(1e-9), "the reserve share is the reserve over it");
            Assert.That(report.PayloadKg, Is.EqualTo(estimate).Within(0.10 * estimate), "the hall estimate is within a tenth of the proof");
            Assert.That(report.ReserveMs, Is.GreaterThan(0), "trimmed a little under the estimate, it has something to spare");
            Assert.That(report.Program.TargetAltitudeM, Is.EqualTo(AscentMission.TargetAltitude));
            PerformanceStanding standing = rig.Performance.Standing(state, sheet, destination);
            Assert.That(standing.Basis, Is.EqualTo(PerformanceBasis.Proven));
            Assert.That(rig.Performance.MaxPayloadKg(state, sheet, destination), Is.EqualTo(report.PayloadKg));
            Assert.That(rig.Performance.Estimate(state, sheet, destination, report.PayloadKg).SpeedToSpareMs, Is.EqualTo(0).Within(0.5), "the proven curve meets zero at the proven payload");
            Assert.That(rig.Performance.Estimate(state, sheet, destination, 0.8 * report.PayloadKg).SpeedToSpareMs, Is.GreaterThan(100));

            // The rehearsal stream: one line a flight, counted up to the proof's own count, the best reserve never falling within the trim.
            Assert.That(stream.Heard.Count, Is.EqualTo(report.Flights));
            Assert.That(stream.Heard[stream.Heard.Count - 1].Flights, Is.EqualTo(report.Flights));
            Assert.That(stream.Heard[0].Last, Is.Not.Null);
            Assert.That(stream.Heard[0].Fingerprint, Is.EqualTo(ticket.Fingerprint));
            double best = double.NaN;
            foreach (ProofActivity a in stream.Heard)
            {
                Assert.That(a.Planned, Is.GreaterThanOrEqualTo(a.Flights));
                if (a.Stage == ProofProgress.TrimStage && !double.IsNaN(a.BestReserveMs))
                {
                    Assert.That(double.IsNaN(best) || a.BestReserveMs >= best);
                    best = a.BestReserveMs;
                }
            }
        }
    }
}
