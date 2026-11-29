using System.Collections.Generic;
using System.Globalization;
using Spatium.Core.Proving;
using Spatium.Core.Sheets;

namespace Spatium.Tests.EditMode.Core.Support.Sheets
{
    /// <summary>
    /// One of the autopilot spike's designs in the spike's own shorthand (2026-11-28; test data): per stage a diameter family, tank
    /// segments, an engine type and count, and a payload mass. <see cref="ToSheet"/> is the rocket sheet the shipped generator builds
    /// (<see cref="TestSheets"/>).
    /// </summary>
    public sealed class SheetDesign
    {
        public string Name;

        /// <summary>37 = the 3.7 m family (LV-1 parts), 90 = the 9 m family (LV-9 parts; a 3.7 m third stage as LV-9's).</summary>
        public int Family;

        public int StageCount;

        /// <summary>S1: 3.7 m — l16 tanks (+ one 6 m section when <see cref="S1Short"/>); 9 m — 8 m sections.</summary>
        public int S1Tanks;

        public bool S1Short;
        public int S1Engines;

        /// <summary>S2: 3.7 m — l16 tanks above the 6 m engine tank; 9 m — 8 m sections on the 7-node mount.</summary>
        public int S2Tanks;

        public string S2Engine = "engine_vacuum";
        public int S2Engines = 1;

        /// <summary>S3 (3.7 m always): l16 tanks above the 6 m engine tank.</summary>
        public int S3Tanks;

        public string S3Engine = "engine_vacuum";
        public double Payload;

        /// <summary>The design as a rocket sheet: the stages bottom-up with their tank lengths in metres (16 m and 8 m sections, the 6 m engine tank).</summary>
        public RocketSheet ToSheet()
        {
            var stages = new List<SheetStage>();
            if (Family == 37)
            {
                stages.Add(new SheetStage(3.7, 16.0 * S1Tanks + (S1Short ? 6.0 : 0.0), "engine_booster", S1Engines));
                stages.Add(new SheetStage(3.7, 16.0 * S2Tanks + 6.0, S2Engine, S2Engines));
            }
            else
            {
                stages.Add(new SheetStage(9.0, 8.0 * S1Tanks, "engine_heavy", S1Engines));
                stages.Add(new SheetStage(9.0, 8.0 * S2Tanks, "engine_heavy", S2Engines));
            }

            if (StageCount == 3)
            {
                stages.Add(new SheetStage(3.7, 16.0 * S3Tanks + 6.0, S3Engine, 1));
            }

            return new RocketSheet(Name ?? ToString(), stages, Payload, TestSheets.Fairing);
        }

        public SheetDesign With(double payload)
        {
            var copy = (SheetDesign)MemberwiseClone();
            copy.Payload = payload;
            return copy;
        }

        public override string ToString()
        {
            string s1 = Family == 37 ? $"{S1Tanks}x16{(S1Short ? "+6" : "")} {S1Engines}xB" : $"{S1Tanks}x8m {S1Engines}xH";
            string s2 = Family == 37 ? $"{S2Tanks}x16+6 {S2Engines}x{Short(S2Engine)}" : $"{S2Tanks}x8m {S2Engines}xH";
            string s3 = StageCount == 3 ? $" / {S3Tanks}x16+6 1x{Short(S3Engine)}" : "";
            return $"{(Family == 37 ? "3.7" : "9.0")}m {s1} / {s2}{s3} / P {Payload / 1000:F1} t";
        }

        static string Short(string engine) => engine == "engine_vacuum" ? "V" : engine == "engine_booster" ? "B" : engine == "engine_heavy" ? "H" : "L";
    }

    /// <summary>
    /// The spike's designs through the shipped generator (<see cref="SheetVehicleBuilder"/> over the LV-1 and LV-9 hand copies,
    /// <see cref="TestLv9"/>, and the stock parts table): with structure that sizes to its load (what ships), or on the stock parts as the
    /// spike built them (the designs' payloads were solved on those).
    /// </summary>
    public static class TestSheets
    {
        /// <summary>The fairing every spike design carries.</summary>
        public const string Fairing = "fairing_3m7";

        /// <summary>
        /// The sizing rule for the program the proofs fly (its home: <see cref="Spatium.Tests.EditMode.Sim.AscentMission.Lv1Parameters"/>' acceleration limit
        /// and the trim grid's highest max-Q setting).
        /// </summary>
        public static SheetStructureSettings StructureSettings
        {
            get
            {
                Spatium.Core.Flight.AscentParameters program = Spatium.Tests.EditMode.Sim.AscentMission.Lv1Parameters;
                double maxQ = 0;
                foreach (double limit in AscentTrimSettings.Default(program, 1).DynamicPressureLimits)
                {
                    maxQ = System.Math.Max(maxQ, limit);
                }

                return SheetStructureSettings.For(program.MaxAcceleration, maxQ);
            }
        }

        /// <summary>The shipped builder over the test catalogue with load-sized structure.</summary>
        public static SheetVehicleBuilder Builder() => new SheetVehicleBuilder(TestLv9.Catalog(), SheetPartsTable.Stock(), new LoadSizedStructure(StructureSettings));

        /// <summary>The shipped builder over the test catalogue on the stock parts.</summary>
        public static SheetVehicleBuilder StockBuilder() => new SheetVehicleBuilder(TestLv9.Catalog(), SheetPartsTable.Stock(), new StockSheetStructure());

        /// <summary>The design as it ships: structure sized to its load.</summary>
        public static SheetVehicle Build(SheetDesign d) => Build(Builder(), d.ToSheet());

        /// <summary>The design on the stock parts (the spike's generator, exactly).</summary>
        public static SheetVehicle BuildStock(SheetDesign d) => Build(StockBuilder(), d.ToSheet());

        /// <summary>
        /// The shipped hall estimate over the test bodies, with the proof's own weak-stage figure (its home: <see cref="AscentTrimSettings"/>).
        /// </summary>
        public static SheetEstimate Estimate() => new SheetEstimate(TestBodies.CreateCatalog(), SheetEstimateSettings.Default,
            AscentTrimSettings.Default(Spatium.Tests.EditMode.Sim.AscentMission.Lv1Parameters, 1).WeakStageThrustToWeight);

        /// <summary>200 km due east from the Cape: the orbit the spike's designs were drawn for.</summary>
        public static AscentTarget LowOrbit => AscentTarget.DueEast(TestVehicles.Cape, Spatium.Tests.EditMode.Sim.AscentMission.TargetAltitude);

        public static SheetVehicle Build(ISheetVehicleBuilder builder, IRocketSheet sheet)
        {
            if (!builder.TryBuild(sheet, out SheetVehicle vehicle, out string problem))
            {
                throw new System.ArgumentException(problem);
            }

            return vehicle;
        }

        public static string F(double v, int digits = 0) => v.ToString("F" + digits, CultureInfo.InvariantCulture);
    }
}
