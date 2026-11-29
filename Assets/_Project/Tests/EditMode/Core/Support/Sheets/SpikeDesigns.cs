using System;
using System.Collections.Generic;

namespace Spatium.Tests.EditMode.Core.Support.Sheets
{
    /// <summary>
    /// The autopilot spike's 49 designs (2026-11-28, <c>spike/autopilot-design-sweep</c>; test data): stack configurations from the existing
    /// parts, each at one or two hall margins (the payload solved so the hall's LEO margin is that many m/s; −200 = short by the hall's own
    /// estimate), with the spike's verdicts — which fly (some open-loop setting of 225 reached 200 km with every joint holding) and why the
    /// others cannot (<see cref="Refusal"/>: an upper stage that cannot hold itself up, ignition thrust-to-weight under 1, or plainly not
    /// enough Δv). Computed once per process (the hall analyses take a few seconds).
    /// </summary>
    public static class SpikeDesigns
    {
        /// <summary>Why the spike found a design cannot fly.</summary>
        public enum Refusal
        {
            None,
            WeakUpperStage,
            NotEnoughDeltaV,
        }

        public sealed class Entry
        {
            public int Index;
            public SheetDesign Design;
            public double TargetMargin;
            public HallNumbers Numbers;
            public Refusal Expected;

            public bool Flies => Expected == Refusal.None;
            public override string ToString() => $"#{Index} {Design}";
        }

        /// <summary>The 25 the spike flew (any of its 225 settings reached orbit with every joint holding).</summary>
        public static readonly int[] Flyable = { 1, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 25, 26, 27, 29, 30, 32, 34, 36, 37, 38, 39, 46 };

        /// <summary>Of the 24 others, those whose weakest upper stage lights at a thrust-to-weight under 1 (0.22–0.85).</summary>
        public static readonly int[] WeakUpper = { 17, 18, 19, 20, 21, 22, 23, 24, 28, 33, 40, 41, 42, 43, 44, 45, 47, 49 };

        static SheetDesign D37(int s1, bool s1Short, int e1, int s2, string engine2, int stages = 2, int s3 = 0, string engine3 = V) =>
            new SheetDesign
            {
                Family = 37, StageCount = stages, S1Tanks = s1, S1Short = s1Short, S1Engines = e1, S2Tanks = s2, S2Engine = engine2, S3Tanks = s3,
                S3Engine = engine3, Payload = 10000,
            };

        static SheetDesign D90(int s1, int e1, int s2, int e2, int stages = 2, int s3 = 0, string engine3 = V) =>
            new SheetDesign
            {
                Family = 90, StageCount = stages, S1Tanks = s1, S1Engines = e1, S2Tanks = s2, S2Engine = "engine_heavy", S2Engines = e2, S3Tanks = s3,
                S3Engine = engine3, Payload = 60000,
            };

        const string V = "engine_vacuum", B = "engine_booster", L = "engine_lander";

        static IEnumerable<(SheetDesign, double[])> Configs()
        {
            // 3.7 m, two stages, the 6 m upper stage (upper T/W ≈ 1.3–1.6).
            yield return (D37(2, false, 9, 0, V), new[] { 600.0, 150.0 });
            yield return (D37(2, false, 8, 0, V), new[] { 300.0 });
            yield return (D37(2, true, 8, 0, V), new[] { 500.0, 100.0 });
            yield return (D37(2, true, 9, 0, V), new[] { 300.0 });
            yield return (D37(3, false, 9, 0, V), new[] { 400.0, 100.0 });
            yield return (D37(3, false, 8, 0, V), new[] { 300.0 });
            yield return (D37(3, true, 9, 0, V), new[] { 300.0 });
            yield return (D37(3, true, 8, 0, V), new[] { 500.0, 150.0 });
            yield return (D37(4, false, 9, 0, V), new[] { 300.0 });
            yield return (D37(3, false, 9, 0, B), new[] { 300.0 });
            yield return (D37(1, true, 5, 0, V), new[] { 100.0 });
            yield return (D37(1, false, 5, 0, V), new[] { 0.0 });
            // 3.7 m, two stages, a 22 m upper stage (upper T/W ≈ 0.45).
            yield return (D37(2, false, 9, 1, V), new[] { 600.0, 150.0 });
            yield return (D37(2, true, 9, 1, V), new[] { 300.0 });
            yield return (D37(3, false, 9, 1, V), new[] { 300.0 });
            yield return (D37(1, true, 9, 1, V), new[] { 300.0 });
            yield return (D37(1, false, 9, 1, V), new[] { 200.0 });
            yield return (D37(2, false, 8, 1, V), new[] { 300.0 });
            yield return (D37(2, false, 9, 1, B), new[] { 200.0 });
            // 3.7 m, three stages.
            yield return (D37(3, false, 9, 0, B, 3, 0, V), new[] { 400.0, 100.0 });
            yield return (D37(2, false, 9, 0, V, 3, 0, V), new[] { 300.0 });
            yield return (D37(3, true, 9, 0, V, 3, 0, L), new[] { 300.0 });
            yield return (D37(4, false, 9, 0, B, 3, 0, V), new[] { 300.0 });
            // 9 m, two stages.
            yield return (D90(2, 12, 1, 3), new[] { 600.0, 150.0 });
            yield return (D90(3, 12, 1, 3), new[] { 300.0 });
            yield return (D90(3, 12, 2, 3), new[] { 300.0 });
            yield return (D90(3, 16, 2, 4), new[] { 600.0, 100.0 });
            yield return (D90(4, 16, 2, 3), new[] { 300.0 });
            yield return (D90(4, 12, 1, 4), new[] { 300.0 });
            yield return (D90(6, 22, 2, 4), new[] { 300.0 });
            yield return (D90(6, 18, 2, 3), new[] { 300.0 });
            yield return (D90(4, 18, 3, 3), new[] { 300.0 });
            yield return (D90(6, 22, 3, 4), new[] { 150.0 });
            // 9 m, three stages (a 3.7 m third stage, as LV-9's).
            yield return (D90(3, 12, 1, 3, 3, 1, V), new[] { 300.0 });
            yield return (D90(4, 16, 2, 4, 3, 1, V), new[] { 500.0, 100.0 });
            yield return (D90(6, 22, 2, 4, 3, 1, V), new[] { 300.0 });
            yield return (D90(4, 18, 1, 3, 3, 0, V), new[] { 300.0 });
            yield return (D90(6, 30, 3, 7, 3, 1, V), new[] { 300.0 });
            // Short by the hall's own budget.
            yield return (D37(2, false, 9, 0, V), new[] { -200.0 });
            yield return (D90(3, 12, 2, 3), new[] { -200.0 });
        }

        static readonly Lazy<List<Entry>> Designs = new Lazy<List<Entry>>(Build, System.Threading.LazyThreadSafetyMode.ExecutionAndPublication);

        /// <summary>The 49 designs, payload solved and analysed, in the spike's order (<see cref="Entry.Index"/> 1–49).</summary>
        public static IReadOnlyList<Entry> All() => Designs.Value;

        /// <summary>Design #<paramref name="index"/> (1-based, the spike's numbering).</summary>
        public static Entry Get(int index) => Designs.Value[index - 1];

        static List<Entry> Build()
        {
            var all = new List<Entry>();
            foreach ((SheetDesign config, double[] margins) in Configs())
            {
                foreach (double margin in margins)
                {
                    int index = all.Count + 1;
                    SheetDesign d = config.With(SheetAnalysis.PayloadForMargin(config, margin));
                    HallNumbers n = SheetAnalysis.Analyse(d);
                    n.HallPayload = SheetAnalysis.HallPayload(d);
                    all.Add(new Entry
                    {
                        Index = index, Design = d, TargetMargin = margin, Numbers = n,
                        Expected = Array.IndexOf(Flyable, index) >= 0 ? Refusal.None
                            : Array.IndexOf(WeakUpper, index) >= 0 ? Refusal.WeakUpperStage : Refusal.NotEnoughDeltaV,
                    });
                }
            }

            return all;
        }
    }
}
