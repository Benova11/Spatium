using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Spatium.Core.Assembly;
using Spatium.Core.Vehicles;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Core.AssemblyModel
{
    /// <summary>
    /// The capsule's built-in parachutes give it a "deploy" stage action in the hall (M5 T3). The stock LV-9 gains one stage, last: the
    /// chutes (13; without it the hall flags the capsule as an unstaged activatable part); auto-staging puts the capsule's deploy last
    /// too — after the heat shield's separation, never ahead of a launch stage — and the staging checks raise nothing on the stock list.
    /// </summary>
    public sealed class CapsuleChuteStagingTests
    {
        [Test]
        public void The_stock_LV9_list_is_unchanged_and_auto_staging_puts_the_chutes_last()
        {
            PartCatalog catalog = TestLv9.Catalog();
            var rig = new AssemblyRig(catalog);
            VehicleDesign design = rig.Converter.FromBlueprint(TestLv9.Lv9(catalog));
            Assert.That(design.Stages.Count, Is.EqualTo(13), "the authored list");
            Assert.That(design.StageOf(TestLv9.Capsule1), Is.EqualTo(12), "the chutes, last");

            IReadOnlyList<DesignStage> built = rig.AutoStaging.Build(design);
            int chutes = -1, shield = -1;
            for (int s = 0; s < built.Count; s++)
            {
                chutes = built[s].PartInstanceIds.Contains(TestLv9.Capsule1) ? s : chutes;
                shield = built[s].PartInstanceIds.Contains(TestLv9.HeatShield) ? s : shield;
            }

            TestContext.WriteLine($"auto: {built.Count} stages, heat shield at {shield}, capsule chutes at {chutes}");
            Assert.That(chutes, Is.EqualTo(built.Count - 1), "the chutes fire last");
            Assert.That(chutes, Is.GreaterThan(shield), "after the heat shield's separation");

            IReadOnlyList<StagingIssue> issues = rig.StagingChecks.Check(design);
            foreach (StagingIssue issue in issues)
            {
                TestContext.WriteLine($"stock check: {issue.Id}");
            }

            Assert.That(issues, Is.Empty, "the stock list raises nothing");
        }
    }
}
