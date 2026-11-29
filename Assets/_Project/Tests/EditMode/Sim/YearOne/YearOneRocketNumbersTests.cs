using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Threading;
using NUnit.Framework;
using Spatium.Core.Math;
using Spatium.Core.Proving;
using Spatium.Core.Sheets;
using Spatium.Core.Vehicles;
using Spatium.Tests.EditMode.Core.Support;
using Spatium.Tests.EditMode.Core.Support.Sheets;

namespace Spatium.Tests.EditMode.Sim.YearOne
{
    /// <summary>
    /// Where the company game's real-numbers year one gets its rocket numbers (S8 T2). <c>Spatium.Company</c> compiles without Core, so
    /// the simulation's figures cross as <b>recorded data</b>: this fixture runs the shipped sheet builder and hall estimate over the
    /// year-one design space and prints the table the company tests' stand-in reads
    /// (<c>Tests/EditMode/Company/Support/RealNumbers/RecordedSheets.cs</c> — paste the output there when parts, the estimate or the
    /// program change), and proves the starting rocket by flying it (the figures recorded in <c>RealYearOneScenario</c>).
    /// <para><b>The design space.</b> 3.7 m parts only. Booster: 32, 38, 48, 54 or 64 m of tank (sheet steps 1–5: the lengths the 16 m and
    /// 6 m sections make) on the nine-engine thrust structure with 8 or 9 engines. Upper stage: the 6 m engine tank alone or under one 6 m
    /// section (steps 1–2; a 22 m upper stage lights under a thrust-to-weight of 0.5 and is refused), one engine. Engines: Torch =
    /// <c>engine_booster</c> as it is; Vela = <c>engine_vacuum</c> as it is; Halcyon = a stated variant of <c>engine_booster</c>
    /// (<see cref="HalcyonVariant"/>), which the parts catalogue does not have yet.</para>
    /// <para><b>The orbits.</b> Low orbit: 200 km circular due east from 28.5° N. Polar: 200 km circular at 90°. The estimate is fitted to
    /// the first; the second rests on its rotation term and on the one proof flown here.</para>
    /// </summary>
    [Category("LongRun")]
    public sealed class YearOneRocketNumbersTests
    {
        /// <summary>
        /// Halcyon, the staged-combustion variant of <c>engine_booster</c> (not in the catalogue): vacuum thrust 850 → 980 kN, specific
        /// impulse 327/300 s → 347/318 s (vacuum/sea level, +6 %), dry mass 470 → 540 kg; everything else the booster engine's.
        /// </summary>
        public const string HalcyonVariant = "engine_booster_sc";

        const double HalcyonThrust = 980000, HalcyonIspVacuum = 347, HalcyonIspSeaLevel = 318, HalcyonDryMass = 540;

        static readonly (string id, string part)[] Engines = { ("torch", "engine_booster"), ("hal", HalcyonVariant), ("vela", "engine_vacuum") };
        static readonly double[] BoosterTank = { 32, 38, 48, 54, 64 };
        static readonly double[] UpperTank = { 6, 12 };
        static readonly int[] BoosterEngines = { 8, 9 };

        /// <summary>The payloads each sheet's reserve is recorded at, kg.</summary>
        const double PayloadStep = 1000;

        const int PayloadPoints = 29;

        [SetUp]
        public void OnlyWhenRequested() => LongRunGate.RequireRequest();

        static PartCatalog Catalog()
        {
            PartCatalog stock = TestLv9.Catalog();
            var all = new List<PartDefinition>(stock.Parts);
            PartDefinition booster = stock.Get("engine_booster");
            EngineModuleDefinition engine = null;
            foreach (IPartModuleDefinition module in booster.Modules)
            {
                engine = module as EngineModuleDefinition ?? engine;
            }

            var halcyon = new EngineModuleDefinition(HalcyonThrust, HalcyonIspVacuum, HalcyonIspSeaLevel, engine.MinThrottle, engine.Propellants, engine.GimbalRange,
                engine.Restarts, engine.SpoolTime);
            all.Add(new PartDefinition(HalcyonVariant, "Staged-combustion booster engine", HalcyonDryMass, booster.Radius, booster.Length, booster.CentreOfMassOffset,
                booster.AttachNodes, new IPartModuleDefinition[] { halcyon }, booster.Aero, booster.Structure, booster.Thermal));
            return new PartCatalog(all);
        }

        static SheetVehicleBuilder Builder() => new SheetVehicleBuilder(Catalog(), SheetPartsTable.Stock(), new LoadSizedStructure(TestSheets.StructureSettings));

        static AscentTarget Polar => new AscentTarget(AscentMission.TargetAltitude, 90 * MathD.DegreesToRadians);

        static RocketSheet Sheet(string e1, int n1, double l1, string e2, double l2, double payload) =>
            new RocketSheet(null, new[] { new SheetStage(3.7, l1, e1, n1), new SheetStage(3.7, l2, e2, 1) }, payload, TestSheets.Fairing);

        static string N(double v, string f = "0") => v.ToString(f, CultureInfo.InvariantCulture);

        /// <summary>
        /// Prints the recorded-sheets table (C# rows) and a summary. Each sheet is built at every recorded payload (its structure sized to
        /// that load) and the hall estimate's reserve read at it; the masses and thrusts are the build's at 10 t.
        /// </summary>
        [Test]
        public void Print_the_recorded_sheets_table()
        {
            SheetVehicleBuilder builder = Builder();
            SheetEstimate estimate = TestSheets.Estimate();
            var rows = new StringBuilder();
            var summary = new StringBuilder("sheet | lift-off t | T/W | LEO t | polar t\n");
            foreach ((string id1, string part1) in Engines)
            {
                if (id1 == "vela")
                {
                    continue;
                }

                foreach (int n1 in BoosterEngines)
                for (int s1 = 0; s1 < BoosterTank.Length; s1++)
                foreach ((string id2, string part2) in Engines)
                for (int s2 = 0; s2 < UpperTank.Length; s2++)
                {
                    SheetMassStatement at10 = TestSheets.Build(builder, Sheet(part1, n1, BoosterTank[s1], part2, UpperTank[s2], 10000)).Mass;
                    var leo = new StringBuilder();
                    var polar = new StringBuilder();
                    for (int i = 0; i < PayloadPoints; i++)
                    {
                        double payload = System.Math.Max(PayloadPartDesign.MinimumPayload, i * PayloadStep);
                        SheetMassStatement mass = TestSheets.Build(builder, Sheet(part1, n1, BoosterTank[s1], part2, UpperTank[s2], payload)).Mass;
                        leo.Append(i > 0 ? ", " : "").Append(N(estimate.Estimate(mass, TestSheets.LowOrbit, TestVehicles.Cape).Reserve));
                        polar.Append(i > 0 ? ", " : "").Append(N(estimate.Estimate(mass, Polar, TestVehicles.Cape).Reserve));
                    }

                    SheetStageMass b = at10.Stages[0], u = at10.Stages[1];
                    rows.AppendLine($"            new RecordedSheet(\"{id1}\", {n1}, {s1 + 1}, \"{id2}\", {s2 + 1}, {N(at10.LiftOffMass - at10.PayloadMass)}, {N(b.SeaLevelThrust)}, " +
                                    $"{N(b.Propellant)}, {N(u.InertMass)}, {N(u.Propellant)}, {N(u.VacuumThrust)}, {N(u.VacuumIsp)}, {N(at10.FairingMass)},");
                    rows.AppendLine($"                new[] {{ {leo} }},");
                    rows.AppendLine($"                new[] {{ {polar} }}),");
                    SheetEstimateResult a = estimate.Estimate(at10, TestSheets.LowOrbit, TestVehicles.Cape), p = estimate.Estimate(at10, Polar, TestVehicles.Cape);
                    summary.AppendLine($"{id1} x{n1} {BoosterTank[s1]} m / {id2} {UpperTank[s2]} m | {N(at10.LiftOffMass / 1000)} | {N(a.LiftOffThrustToWeight, "0.00")} | " +
                                       $"{N(a.Payload / 1000, "0.00")} | {N(p.Payload / 1000, "0.00")}");
                }
            }

            TestContext.WriteLine(summary.ToString());
            TestContext.WriteLine(rows.ToString());
            string path = Environment.GetEnvironmentVariable("SPATIUM_YEAR_ONE_TABLE");
            if (!string.IsNullOrEmpty(path))
            {
                System.IO.File.WriteAllText(path, summary + "\n" + rows);
            }
        }

        /// <summary>
        /// Proofs by flying, beside the estimate, of the starting rocket (Torch ×9 on 38 m, Torch ×1 on 6 m) and of a stretched one with a
        /// second engine line (Torch ×9 on 48 m, Vela on 12 m), to low orbit and to polar orbit: the figures <c>RealYearOneScenario</c> and
        /// the stand-in's calibration record (2026-11-29: 11.44 t and 8.58 t; 18.94 t and 14.95 t). Wide bands only — the recorded numbers
        /// are the report's.
        /// </summary>
        [TestCase("engine_booster", 38.0, "engine_booster", 6.0, false, 10000.0)]
        [TestCase("engine_booster", 38.0, "engine_booster", 6.0, true, 8000.0)]
        [TestCase("engine_booster", 48.0, "engine_vacuum", 12.0, false, 17000.0)]
        [TestCase("engine_booster", 48.0, "engine_vacuum", 12.0, true, 13000.0)]
        public void A_year_one_rocket_is_proven_by_flying(string boosterEngine, double boosterTank, string upperEngine, double upperTank, bool polar, double drawnFor)
        {
            AscentTarget target = polar ? Polar : TestSheets.LowOrbit;
            SheetVehicle vehicle = TestSheets.Build(Builder(), Sheet(boosterEngine, 9, boosterTank, upperEngine, upperTank, drawnFor));
            SheetEstimateResult estimate = TestSheets.Estimate().Estimate(vehicle.Mass, target, TestVehicles.Cape);
            int threads = System.Math.Max(1, Environment.ProcessorCount - 1);
            var runner = new AscentRunner(TestSimulation.EarthFactory());
            AscentTrimSettings settings = AscentTrimSettings.Default(AscentMission.Lv1Parameters, threads);
            var proof = new FlightProof(new AscentTrim(runner, new PadReadout(TestSimulation.EarthFactory()), settings), runner, settings);
            ProofResult result = proof.Prove(vehicle, target, new ProofOptions(TestVehicles.Cape, null), CancellationToken.None).GetAwaiter().GetResult();
            TestContext.WriteLine($"{target}: lift-off {N(vehicle.Mass.LiftOffMass / 1000, "0.0")} t; proven {N(result.Payload / 1000, "0.00")} t; estimate {N(estimate.Payload / 1000, "0.00")} t");
            TestContext.WriteLine(result.ToString());
            Assert.That(result.Flies, Is.True, result.Reason);
            Assert.That(result.Payload, Is.EqualTo(estimate.Payload).Within(0.10 * estimate.Payload), "the estimate the recorded table is made of");
        }
    }
}
