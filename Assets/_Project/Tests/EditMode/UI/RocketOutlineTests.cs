using System.Linq;
using NUnit.Framework;
using Spatium.UI.Company;

namespace Spatium.Tests.EditMode.UI
{
    /// <summary>The design desk's side-on drawing follows the sheet (S8 T5): tanks at their own lengths and widths, an engine a bell, a longer tank a taller rocket by exactly that.</summary>
    public sealed class RocketOutlineTests
    {
        static RocketOutline Wren(double boosterTank, int boosterEngines, double upperTank) => RocketOutline.Of(new[]
        {
            new OutlineStage(boosterTank, 3.7, boosterEngines),
            new OutlineStage(upperTank, 3.7, 1),
        }, true);

        static OutlinePart Tank(RocketOutline outline, int stage) => outline.Parts.Single(p => p.Kind == OutlinePartKind.Tank && p.Stage == stage);

        [Test]
        public void The_tanks_are_drawn_at_the_sheets_lengths_and_widths_and_the_parts_stack_without_gaps()
        {
            RocketOutline outline = Wren(38, 9, 6);

            Assert.That(Tank(outline, 0).Height, Is.EqualTo(38).Within(1e-9));
            Assert.That(Tank(outline, 1).Height, Is.EqualTo(6).Within(1e-9));
            Assert.That(Tank(outline, 0).Height / Tank(outline, 1).Height, Is.EqualTo(38.0 / 6.0).Within(1e-9), "the stages' proportions are the sheet's");
            Assert.That(Tank(outline, 0).Width, Is.EqualTo(3.7).Within(1e-9));
            Assert.That(outline.Parts.Select(p => p.Kind), Is.EqualTo(new[]
            {
                OutlinePartKind.Engines, OutlinePartKind.Tank, OutlinePartKind.Interstage, OutlinePartKind.Tank, OutlinePartKind.NoseCover,
            }), "bottom-up: the booster's engines, its tank, the ring, the upper tank, the nose cover");
            for (int i = 1; i < outline.Parts.Count; i++)
            {
                Assert.That(outline.Parts[i].Bottom, Is.EqualTo(outline.Parts[i - 1].Top).Within(1e-9), "part " + i + " stands on the one below");
            }

            Assert.That(outline.Parts[0].Bottom, Is.EqualTo(0), "on the ground");
            Assert.That(outline.Height, Is.EqualTo(outline.Parts.Sum(p => p.Height)).Within(1e-9));
        }

        [Test]
        public void A_longer_tank_is_a_taller_rocket_by_exactly_that_and_lifts_everything_above_it()
        {
            RocketOutline built = Wren(38, 9, 6), stretched = Wren(48, 9, 6);

            Assert.That(stretched.Height - built.Height, Is.EqualTo(10).Within(1e-9));
            Assert.That(Tank(stretched, 1).Bottom - Tank(built, 1).Bottom, Is.EqualTo(10).Within(1e-9), "the upper stage rides up with the stretch");
            Assert.That(Tank(stretched, 0).Bottom, Is.EqualTo(Tank(built, 0).Bottom).Within(1e-9), "the booster still stands on its engines");

            RocketOutline longUpper = Wren(38, 9, 12);
            Assert.That(longUpper.Height - built.Height, Is.EqualTo(6).Within(1e-9));
            Assert.That(Tank(longUpper, 1).Bottom, Is.EqualTo(Tank(built, 1).Bottom).Within(1e-9));
        }

        [Test]
        public void The_engine_count_and_the_nose_cover_are_the_sheets()
        {
            OutlinePart Engines(RocketOutline o, int stage) =>
                o.Parts.Single(p => p.Stage == stage && (p.Kind == OutlinePartKind.Engines || p.Kind == OutlinePartKind.Interstage));

            Assert.That(Engines(Wren(38, 9, 6), 0).Count, Is.EqualTo(9));
            Assert.That(Engines(Wren(38, 8, 6), 0).Count, Is.EqualTo(8));
            Assert.That(Engines(Wren(38, 8, 6), 1).Count, Is.EqualTo(1), "the upper stage's engine, inside the ring");
            Assert.That(Wren(38, 8, 6).Height, Is.EqualTo(Wren(38, 9, 6).Height).Within(1e-9), "an engine more or less does not change the length");

            RocketOutline bare = RocketOutline.Of(new[] { new OutlineStage(38, 3.7, 9), new OutlineStage(6, 3.7, 1) }, false);
            Assert.That(bare.Parts.Any(p => p.Kind == OutlinePartKind.NoseCover), Is.False);
            Assert.That(Wren(38, 9, 6).Height - bare.Height, Is.EqualTo(RocketOutline.NoseHeight * 3.7).Within(1e-9));
        }
    }
}
