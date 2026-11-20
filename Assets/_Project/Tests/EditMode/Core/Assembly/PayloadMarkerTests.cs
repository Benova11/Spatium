using System.Collections.Generic;
using NUnit.Framework;
using Spatium.Core.Assembly;
using Spatium.Core.Vehicles;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Core.AssemblyModel
{
    /// <summary>
    /// The payload marker (S4 T4): auto-staging proposes it from the payload hardware (brief §A: the stages below the first part
    /// that is not ascent hardware), stock LV-9 gets the value it authors (6), a design with no payload hardware keeps "all
    /// stages"; and the marker is anchored to its stage's identity, so reordering stages in the hall carries it along.
    /// </summary>
    public sealed class PayloadMarkerTests
    {
        [Test]
        public void Auto_staging_proposes_LV9s_authored_marker()
        {
            PartCatalog catalog = TestLv9.Catalog();
            var rig = new AssemblyRig(catalog);
            VehicleDesign design = rig.Converter.FromBlueprint(TestLv9.Lv9(catalog));
            IReadOnlyList<DesignStage> built = rig.AutoStaging.Build(design);
            int proposed = rig.AutoStaging.ProposeAscentStageLimit(design, built);
            TestContext.WriteLine($"LV-9: {built.Count} auto stages, proposed marker {proposed} (authored {TestLv9.AscentStageLimit})");
            Assert.That(proposed, Is.EqualTo(TestLv9.AscentStageLimit));
            Assert.That(rig.AutoStaging.ProposeAscentStageLimit(design, design.Stages), Is.EqualTo(TestLv9.AscentStageLimit), "on its authored list too");
        }

        [Test]
        public void A_design_without_payload_hardware_keeps_all_stages()
        {
            var rig = new AssemblyRig(TestParts.Catalog());
            VehicleDesign design = rig.Converter.FromBlueprint(TestParts.TwoStage());
            IReadOnlyList<DesignStage> built = rig.AutoStaging.Build(design);

            // The test pod has a crew seat: payload. Its stack carries the upper stage, so only S1 and the clamps are the ascent's.
            Assert.That(rig.AutoStaging.ProposeAscentStageLimit(design, built), Is.EqualTo(1), "S1 ignition, clamps");

            // Nothing of the kind on board (no payload hardware): all stages.
            var uncrewed = new AutoStaging(rig.StagingTopology, new NoPayload());
            Assert.That(uncrewed.ProposeAscentStageLimit(design, built), Is.EqualTo(VehicleBlueprint.AllStages));
        }

        sealed class NoPayload : IPayloadHardware
        {
            public bool IsPayload(string partId) => false;
        }

        [Test]
        public void The_marker_follows_its_stage_when_stages_are_reordered()
        {
            PartCatalog catalog = TestLv9.Catalog();
            var rig = new AssemblyRig(catalog);
            VehicleDesign design = rig.Converter.FromBlueprint(TestLv9.Lv9(catalog)).WithAscentStageLimit(TestLv9.AscentStageLimit);
            IReadOnlyList<int> markedStage = design.Stages[TestLv9.AscentStageLimit].PartInstanceIds;

            // Move the first stage to the end: everything before the marker shifts up one.
            DesignEdit moved = rig.StagingOperations.MoveStage(design, 0, design.Stages.Count - 1);
            VehicleDesign after = moved.Design;
            TestContext.WriteLine($"marker {design.AscentStageLimit} → {after.AscentStageLimit}");
            Assert.That(after.Stages[after.AscentStageLimit].PartInstanceIds, Is.EquivalentTo(markedStage), "same stage, new index");
            Assert.That(after.AscentStageLimit, Is.EqualTo(TestLv9.AscentStageLimit - 1));
        }
    }
}
